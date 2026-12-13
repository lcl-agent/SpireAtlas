using System;
using System.Text.RegularExpressions;
namespace Spire {
// A build suffix never changes precedence. A final release follows its prereleases.
// Unknown or malformed versions must not be guessed during workshop reconciliation.
internal sealed class ModVersion {
    static readonly Regex syntax=new Regex(@"^[vV]?([0-9]+(?:\.[0-9]+){1,3})(?:-([A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*))?(?:\+[A-Za-z0-9-]+(?:\.[A-Za-z0-9-]+)*)?\z",RegexOptions.CultureInvariant);
    readonly int[] core=new int[4];
    string[] pre;
    static bool Numeric(string s){return Regex.IsMatch(s,@"^[0-9]+\z");}
    static ModVersion Parse(string s){
        if(string.IsNullOrEmpty(s)||s.Length>128)return null;
        var match=syntax.Match(s);
        if(!match.Success)return null;
        var result=new ModVersion();
        var parts=match.Groups[1].Value.Split('.');
        for(int i=0;i<parts.Length;i++)
            if(!int.TryParse(parts[i],out result.core[i]))return null;
        if(match.Groups[2].Success){
            result.pre=match.Groups[2].Value.Split('.');
            foreach(var part in result.pre)
                if(part.Length>1&&part[0]=='0'&&Numeric(part))return null;
        }
        return result;
    }
    public static int? Compare(string left,string right){
        var a=Parse(left);var b=Parse(right);if(a==null||b==null)return null;
        for(int i=0;i<a.core.Length;i++){
            int delta=a.core[i].CompareTo(b.core[i]);if(delta!=0)return delta;
        }
        if(a.pre==null||b.pre==null)return a.pre==b.pre?0:a.pre==null?1:-1;
        for(int i=0;i<Math.Min(a.pre.Length,b.pre.Length);i++){
            string x=a.pre[i],y=b.pre[i];if(x==y)continue;
            bool nx=Numeric(x),ny=Numeric(y);
            if(nx!=ny)return nx?-1:1;
            if(nx&&x.Length!=y.Length)return x.Length.CompareTo(y.Length);
            return string.CompareOrdinal(x,y);
        }
        return a.pre.Length.CompareTo(b.pre.Length);
    }
}
}
