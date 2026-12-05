using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace RuneManagerModern {
  // Skill-up 5 etoiles : meme principe que le bouton 4 etoiles, mais pour les monstres
  // natifs 5 etoiles. Cibles = nat 5 sur l'ile pas encore au max. Nourriture :
  //  - doublons nat 5 du MEME monstre (meme groupe de competences ET meme element) ranges
  //    dans le stockage scelle. Dans le catalogue, tous les elements d'une famille 5 etoiles
  //    partagent le meme groupe de competences : sans la verification d'element, une
  //    Valkyrie eau serait proposee pour monter une Valkyrie feu, ce que le jeu refuse ;
  //  - les Devilmon (ile, stockage, et surtout stockage de materiaux = inventory_info),
  //    qui montent une competence de n'importe quel monstre.
  //    Ils sont proposes sur chaque carte, mais comptes UNE seule fois dans les totaux.
  public static partial class RuneEngine {
    const int DevilmonMasterId=15105;
    // Angelmon, Rainbowmon et Devilmon sont ranges dans le stockage de materiaux du jeu,
    // exporte dans inventory_info : item_master_type 61, item_master_id = monstre*10000 +
    // classe*100 + niveau (ex. Devilmon 1 etoile niveau 1 = 151050101).
    // En direct : quand on utilise des Devilmon (SacrificeUnit_V4), la reponse du jeu donne le
    // nouveau stock dans inventory_item_list (ex. item_quantity 0). L'export JSON, lui, n'est
    // pas reecrit : ces quantites live remplacent donc celles du JSON jusqu'au prochain import.
    static readonly Dictionary<long,int> LiveInventoryUnits=new Dictionary<long,int>();
    static int UpdateLiveInventoryUnits(Dictionary<string,object> root){
      int changed=0;
      foreach(var x in A(G(root,"inventory_item_list"))){var d=D(x);if(d==null||I(G(d,"item_master_type"))!=61)continue;long id=L(G(d,"item_master_id"));if(id<=0)continue;int q=Math.Max(0,I(G(d,"item_quantity")));int old;if(!LiveInventoryUnits.TryGetValue(id,out old)||old!=q){LiveInventoryUnits[id]=q;changed++;}}
      return changed;
    }
    static int InventoryUnitCount(Dictionary<string,object> root,int masterId){
      int n=0;var seen=new HashSet<long>();
      foreach(var x in A(G(root,"inventory_info"))){var d=D(x);if(d==null||I(G(d,"item_master_type"))!=61)continue;long id=L(G(d,"item_master_id"));if(id/10000!=masterId)continue;seen.Add(id);int live;n+=LiveInventoryUnits.TryGetValue(id,out live)?live:Math.Max(0,I(G(d,"item_quantity")));}
      foreach(var kv in LiveInventoryUnits)if(kv.Key/10000==masterId&&!seen.Contains(kv.Key))n+=kv.Value;
      return n;
    }
    public static bool IsDevilmon(SkillUpMonster m){return m!=null&&string.Equals((m.Name??"").Trim(),"Devilmon",StringComparison.OrdinalIgnoreCase);}
    public static List<SkillUpGroup> AnalyzeSkillUps5(SkillUpRoster roster){
      var owned=roster.Owned;
      var devils=owned.Where(IsDevilmon).ToList();
      for(int i=0;i<roster.DevilmonInventory;i++)devils.Add(new SkillUpMonster{UnitId=-7000000-i,MasterId=DevilmonMasterId,CatalogId=DevilmonMasterId,Name="Devilmon",Family="Devilmon",Element="dark",NaturalStars=1,CurrentStars=1,Level=1,InSealedShrine=true,Protected=false});
      var result=new List<SkillUpGroup>();
      foreach(var targetSet in owned.Where(x=>!x.InSealedShrine&&x.NaturalStars==5).GroupBy(x=>x.MasterId)){
        SkillUpMonster target=targetSet.Where(x=>!x.FullySkilled).OrderByDescending(x=>x.Protected).ThenByDescending(x=>x.CurrentStars).ThenByDescending(x=>x.Level).FirstOrDefault();
        if(target==null||target.SkillUpsToMax<=0||target.SkillUpsUsed>=target.SkillUpsToMax)continue;
        var fodder=owned.Where(x=>x.UnitId!=target.UnitId&&x.InSealedShrine&&x.NaturalStars==5&&x.SkillGroup==target.SkillGroup&&string.Equals(x.Element,target.Element,StringComparison.OrdinalIgnoreCase)).OrderBy(x=>x.Name).ToList();
        fodder.AddRange(devils);
        if(fodder.Count>0)result.Add(new SkillUpGroup{Target=target,Fodders=fodder});
      }
      return result.OrderByDescending(x=>x.Fodders.Count(f=>!IsDevilmon(f))).ThenByDescending(x=>x.UsableUpgrades).ThenBy(x=>x.Target.Family).ThenBy(x=>x.Target.Name).ToList();
    }
    // Total reel de skill-ups faisables : doublons propres a chaque cible, puis les Devilmon
    // (partages entre toutes les cibles) dans la limite de ce qu'il reste a monter.
    public static int SkillUp5UsableTotal(IEnumerable<SkillUpGroup> groups){
      int own=0,leftover=0;var devils=new HashSet<long>();
      foreach(var g in groups){
        int remaining=Math.Max(0,g.Target.SkillUpsToMax-g.Target.SkillUpsUsed);
        int dupes=g.Fodders.Count(f=>!IsDevilmon(f));
        int usedOwn=Math.Min(dupes,remaining);
        own+=usedOwn;leftover+=remaining-usedOwn;
        foreach(var f in g.Fodders)if(IsDevilmon(f))devils.Add(f.UnitId);
      }
      return own+Math.Min(devils.Count,leftover);
    }
  }

  sealed partial class MainForm {
    // Sacrifices masques (unit_master_id) : le monstre n'est plus propose comme nourriture,
    // sur aucune carte (4 et 5 etoiles), et ne compte plus dans les badges. Clic droit sur
    // son portrait dans une carte pour masquer / reafficher. Sauvegarde : SKILLFODDERHIDDEN.
    readonly HashSet<int> hiddenSkillFodderIds=new HashSet<int>();
    List<SkillUpGroup> WithoutHiddenFodder(IEnumerable<SkillUpGroup> groups){
      var result=new List<SkillUpGroup>();
      foreach(var g in groups){
        if(hiddenSkillFodderIds.Count==0||!g.Fodders.Any(f=>hiddenSkillFodderIds.Contains(f.MasterId))){result.Add(g);continue;}
        var kept=g.Fodders.Where(f=>!hiddenSkillFodderIds.Contains(f.MasterId)).ToList();
        if(kept.Count>0)result.Add(new SkillUpGroup{Target=g.Target,Fodders=kept});
      }
      return result;
    }
    void ToggleHiddenFodder(int masterId,Action refresh){
      if(!hiddenSkillFodderIds.Remove(masterId))hiddenSkillFodderIds.Add(masterId);
      SaveEngineSettings();RefreshSkillUpBadge();if(refresh!=null)refresh();
    }
    Button skill5Button;
    readonly CountBadge skill5Badge=new CountBadge();
    List<SkillUpGroup> skillGroups5=new List<SkillUpGroup>();
    void BuildSkill5Button(Color accent){
      skill5Button=NavItem(Loc.T("skillup5"),accent);
      skill5Button.Click+=(s,e)=>ShowSkillUps(5);
      navFlow.Controls.Add(skill5Button);
      ConfigureCountBadge(skill5Badge,5,6,NormalActionBorder);
      skill5Badge.Click+=(s,e)=>skill5Button.PerformClick();
      skill5Button.Controls.Add(skill5Badge);skill5Badge.BringToFront();
    }
    void RefreshSkillUp5Badge(){
      if(skill5Button==null)return;
      if(string.IsNullOrWhiteSpace(currentFile)||!File.Exists(currentFile)){SetCountAlert(skill5Button,skill5Badge,0);return;}
      int count=RuneEngine.SkillUpStockIncluded(currentFile)?RuneEngine.SkillUp5UsableTotal(WithoutHiddenFodder(skillGroups5.Where(x=>!hiddenSkillTargetIds.Contains(x.Target.MasterId)))):0;
      SetCountAlert(skill5Button,skill5Badge,count>0?count:0);
    }
  }
}
