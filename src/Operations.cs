using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace Spire {
internal sealed class Operation {
    public string Time,Action,Subject;
    public static Operation Parse(string line){
        var m=Regex.Match(line,@"^\[(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d)\] (.+)$");
        if(!m.Success)return null;
        string body=m.Groups[2].Value;
        var row=new Operation{Time=m.Groups[1].Value.Substring(5)};
        string[] parts=body.Split(new[]{" → "},StringSplitOptions.None);
        if(parts.Length==2){
            var from=parts[0].Split('\\','/').Last();
            var to=parts[1].Split('\\','/').Last();
            row.Subject=Regex.Replace(from,@"\.json(?:\.off(?:\.bak-[a-f0-9]+)?)?$","",RegexOptions.IgnoreCase);
            if(to.Contains(".off.bak-"))row.Action="归档";
            else if(from.Contains(".off.bak-"))row.Action="恢复";
            else if(to.EndsWith(".off",StringComparison.OrdinalIgnoreCase))row.Action="停用";
            else if(from.EndsWith(".off",StringComparison.OrdinalIgnoreCase))row.Action="启用";
            else return null;
        }else if(body.StartsWith("工坊保护 · ")){row.Action="保护";row.Subject=body.Substring("工坊保护 · ".Length);}
        else if(body.StartsWith("安装 ")){row.Action="安装";row.Subject=body.Substring(3).Split('\\','/').Last();}
        else if(body.StartsWith("操作中断")){row.Action="中断";row.Subject="文件操作中断，详见原始记录";}
        else if(body.StartsWith("已回滚")){row.Action="回滚";row.Subject="已恢复操作前的文件名";}
        else if(body.StartsWith("停用 | ")||body.StartsWith("启用 | ")){
            row.Action=body.Substring(0,2);row.Subject=body.Split('|')[1].Trim();
        }else return null;
        return row;
    }
    public static List<Operation> Read(string file,out string problem){
        problem="";
        var items=new Queue<Operation>();
        if(!File.Exists(file)){problem="还没有操作记录。";return items.ToList();}
        try{
            using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                int n=(int)Math.Min(262144,stream.Length);
                bool tail=stream.Length>n;stream.Seek(-n,SeekOrigin.End);
                byte[] bytes=new byte[n];int pos=0,got;
                while(pos<n&&(got=stream.Read(bytes,pos,n-pos))>0)pos+=got;
                using(var reader=new StreamReader(new MemoryStream(bytes,0,pos))){
                    if(tail)reader.ReadLine();
                    string line;
                    while((line=reader.ReadLine())!=null){
                        if(line.Length>8192)continue;
                        var row=Parse(line);
                        if(row==null)continue;
                        items.Enqueue(row);if(items.Count>60)items.Dequeue();
                    }
                }
            }
        }catch(IOException){problem="暂时无法读取操作记录。";}catch(UnauthorizedAccessException){problem="无法访问操作记录。";}
        return items.Reverse().ToList();
    }
}
}
