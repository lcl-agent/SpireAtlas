using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Spire {
internal sealed partial class NativeOrder {
    int listEnd;
    internal static string SteamRoot {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"SlayTheSpire2\steam");}}
    internal string Account {get{return Path.GetFileName(Backup(""));}}

    // Receipts carry logical changes, never a caller-supplied settings path.
    // Undo only the affected fields, even if other preferences have changed.
    internal void Switches(string home,List<Change> changes,bool recovering,Action check,bool validateOnly){
        var rows=Saved.ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
        var changed=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        var additions=new List<string>();
        var ids=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var c in changes){
            string key="steam_workshop/"+c.NativeId;
            if(Account!=c.Account||!ids.Add(key))throw new IOException("账号已变化或工坊 ID 重复，请刷新后核对。");
            Entry row;
            bool? actual=rows.TryGetValue(key,out row)?(bool?)row.Enabled:null;
            if(recovering&&actual==c.After)continue;
            if(actual!=c.Before||row!=null&&row.Id!=c.NativeId)
                throw new IOException("游戏开关已变化，请刷新后核对 · "+c.Name);
            if(actual==c.After)continue;
            if(row==null){
                if(c.After!=false)throw Bad();
                additions.Add(Data.Json().Serialize(new {id=c.NativeId,is_enabled=false,source="steam_workshop"}));
            }else if(!c.After.HasValue){
                // Never discard extra fields added by a newer game.
                if(Data.Json().Deserialize<Dictionary<string,object>>(row.Raw).Count!=3||row.Enabled)throw Bad();
                changed.Add(key,null);
            }else{
                var cursor=new Cursor(row.Raw);cursor.Field("is_enabled");cursor.Peek();
                string old=row.Enabled?"true":"false";
                if(row.Raw.Substring(cursor.pos,old.Length)!=old)throw Bad();
                changed.Add(key,row.Raw.Substring(0,cursor.pos)+(c.After.Value?"true":"false")+row.Raw.Substring(cursor.pos+old.Length));
            }
        }
        var s=new StringBuilder();
        int count=0;
        s.Append(Saved.Count==0?gaps[0].Substring(0,listEnd):gaps[0]);
        foreach(var row in Saved){
            string raw;
            if(!changed.TryGetValue(row.Key,out raw))raw=row.Raw;
            if(raw==null)continue;
            if(count++>0)s.Append(gaps[row.Slot]);
            s.Append(raw);
        }
        foreach(var raw in additions){
            if(count++>0)s.Append(',');
            s.Append(raw);
        }
        s.Append(Saved.Count==0?gaps[0].Substring(listEnd):gaps.Last());
        var bytes=Utf8.GetBytes(s.ToString());
        var after=Parse(path,bytes).Saved.ToDictionary(x=>x.Key,StringComparer.OrdinalIgnoreCase);
        foreach(var c in changes){
            Entry row;
            if((after.TryGetValue("steam_workshop/"+c.NativeId,out row)?(bool?)row.Enabled:null)!=c.After)throw Bad();
        }
        check();
        if(!validateOnly)Replace(bytes,Path.Combine(home,"switch-"+Account),check);
    }
}
}
