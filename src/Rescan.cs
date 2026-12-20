using System;
using System.IO;
using System.Linq;
namespace Spire {
public partial class Manager {
    static string RowKey(Mod m){return m.RowKey;}
    void Refresh(){
        coverAttempts.Clear();missingCovers=0;
        if(Rescan(false)&&!IsDashboard)InspectWorkshopCover();
    }
    bool Rescan(bool beforeWrite,Catalog automatic=null){
        if(File.Exists(tx.Pending)){if(automatic==null)Review();return false;}
        bool live=automatic!=null;
        var fresh=automatic??Catalog.Load(p,useGameData);
        var delta=new CatalogDelta(cat,fresh);
        if(live&&delta.NewErrors){
            ShowNotice("工坊文件暂时无法完整读取，已保留上次列表和开关。","重新核对",Refresh);
            return false;
        }
        if(live&&delta.Unchanged)return true;
        var page=Capture();
        var lost=switches.Unmatched(fresh);
        if(lost.Count>0){
            var note="以下清单已移除、ID 已变化或存在冲突，无法安全保留开关。\n\n"+
                string.Join("\n",lost.Select(m=>m.Name+"  ·  "+m.Id+"\n"+m.File));
            if(beforeWrite||live){
                ShowNotice("已保留原计划 · "+lost[0].Name+" 等 "+lost.Count+" 项无法匹配，未改动文件。","重新核对",Refresh);
                return false;
            }
            if(!Confirm("有 "+lost.Count+" 项改动无法匹配",note+
                "\n\n继续仅放弃这些未应用的改动。取消可暂时保留原列表和计划。","继续刷新"))return false;
        }

        noticeAction=null;dismissed=false;
        switches.Rebase(fresh);
        AdoptCatalog(fresh);
        var message=beforeWrite||UpdateCount>0||cat.Errors.Count>0?"":"已刷新  ·  "+All.Count+" 个模组"+
            (Dirty.Count==0?"":"  ·  保留 "+Dirty.Count+" 项改动");
        Visit(page,message);
        if(beforeWrite&&(delta.Changed.Count>0||delta.NewErrors)){
            ShowNotice("清单已变化，本次未写入或启动。请核对 "+(delta.Changed.FirstOrDefault()??"读取失败的文件")+" 后重试。",
                UpdateCount>0?"查看更新":"查看列表",()=>Navigate(UpdateCount>0?"updates":delta.NewErrors?"issue":"all"));
            return false;
        }
        return true;
    }
}
}
