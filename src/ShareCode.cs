using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace Spire {
// Portable metadata only. A code never contains a filesystem path or instructions to download.
internal sealed class ShareCode {
    internal sealed class Entry {
        internal string Id,Workshop,Version;
    }
    internal const int MaxCode=65536;
    const int Limit=262144;
    static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
    internal string Game;
    internal readonly List<Entry> Entries=new List<Entry>();
    static InvalidDataException Bad(){return new InvalidDataException("分享码不完整、格式无效或超出上限，请重新复制。");}
    static string Field(string value,bool required=false){
        if(value==null||value.Length>256||(required&&string.IsNullOrWhiteSpace(value))||
           value.Any(c=>char.IsControl(c)||c=='/'||c=='\\'||c==':'))throw Bad();
        return value;
    }
    static string Checksum(byte[] bytes){
        using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes),0,6).Replace("-","");
    }
    internal static string Encode(Catalog cat,bool applied=false){
        var mods=cat.All.Where(m=>applied?m.Original:m.On).OrderBy(m=>m.Id,StringComparer.OrdinalIgnoreCase).ToList();
        if(mods.Count>1024||mods.Any(m=>m.Pair)||mods.GroupBy(m=>m.Id,StringComparer.OrdinalIgnoreCase).Any(g=>g.Count()>1))
            throw new InvalidDataException("请先核对重复 ID、双清单或超过 1024 项的组合。");
        var rows=new List<string>{Field(cat.GameVersion)};
        foreach(var m in mods){
            if(!Regex.IsMatch(m.Workshop,@"\A[0-9]{0,20}\z"))throw Bad();
            rows.Add(Field(m.Id,true)+"\t"+m.Workshop+"\t"+Field(m.Version));
        }
        var bytes=Utf8.GetBytes(string.Join("\n",rows));
        if(bytes.Length>Limit)throw Bad();
        using(var ms=new MemoryStream()){
            using(var zip=new GZipStream(ms,CompressionMode.Compress,true))zip.Write(bytes,0,bytes.Length);
            string code="STA1-"+Checksum(bytes)+"-"+Convert.ToBase64String(ms.ToArray());
            if(code.Length>MaxCode)throw Bad();
            return code;
        }
    }
    internal static ShareCode Decode(string code){
        code=(code??"").Trim();
        if(code.Length<20||code.Length>MaxCode||!code.StartsWith("STA1-",StringComparison.Ordinal)||code[17]!='-')throw Bad();
        byte[] payload;
        try{payload=Convert.FromBase64String(code.Substring(18));}catch(FormatException){throw Bad();}
        using(var zip=new GZipStream(new MemoryStream(payload),CompressionMode.Decompress))
        using(var output=new MemoryStream()){
            byte[] buf=new byte[4096];int n;
            while((n=zip.Read(buf,0,buf.Length))>0){
                if(output.Length+n>Limit)throw Bad();output.Write(buf,0,n);
            }
            var bytes=output.ToArray();
            if(Checksum(bytes)!=code.Substring(5,12))throw Bad();
            var lines=Utf8.GetString(bytes).Split('\n');
            if(lines.Length>1025)throw Bad();
            var result=new ShareCode{Game=Field(lines[0])};
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var line in lines.Skip(1)){
                var f=line.Split('\t');
                if(f.Length!=3||!Regex.IsMatch(f[1],@"\A[0-9]{0,20}\z")||!seen.Add(f[0]))throw Bad();
                result.Entries.Add(new Entry{Id=Field(f[0],true),Workshop=f[1],Version=Field(f[2])});
            }
            return result;
        }
    }
    internal sealed class Comparison {
        internal readonly Dictionary<Mod,bool> Changes=new Dictionary<Mod,bool>();
        internal readonly List<string> Problems=new List<string>(),Versions=new List<string>();
        internal readonly List<Entry> Missing=new List<Entry>();
        internal bool Compatible {get{return Problems.Count==0&&Versions.Count==0;}}
    }
    internal Comparison Compare(Catalog cat){
        var result=new Comparison();
        var local=cat.All.ToLookup(m=>m.Id,StringComparer.OrdinalIgnoreCase);
        var targets=new HashSet<Mod>();
        if(Game!=""&&cat.GameVersion!=""&&Game!=cat.GameVersion)result.Versions.Add("游戏  "+cat.GameVersion+" → "+Game);
        foreach(var e in Entries){
            var found=local[e.Id].Where(m=>m.Workshop==e.Workshop).ToList();
            if(found.Count!=1||found[0].Pair){
                result.Problems.Add(e.Id+(found.Count>0?" · 清单不唯一":local.Contains(e.Id)?" · 来源不同":" · 缺少模组"));
                if(found.Count==0&&e.Workshop!="")result.Missing.Add(e);
                continue;
            }
            var mod=found[0];targets.Add(mod);
            if(mod.Version!=e.Version)result.Versions.Add(mod.Name+"  "+mod.Version+" → "+e.Version);
        }
        foreach(var m in cat.All){
            var on=targets.Contains(m);
            if(m.On==on)continue;
            if(m.Pair)result.Problems.Add(m.Id+" · 请核对双清单");
            else result.Changes[m]=on;
        }
        return result;
    }
}
}
