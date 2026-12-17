using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using System.Globalization;

namespace TagBlaster {
public class Product {
    public string Sku="", Code="", Model="", Color="", Name="", Category="", Subcategory="";
    public DateTime LastPrintedUtc;
    public string[] Fields {get {return new[]{Sku, Code, Model, Color, Name, Category, Subcategory};}}
    public void Validate() {
        if (String.IsNullOrWhiteSpace(Sku)) throw new Exception("Заполните артикул.");
        if (!Regex.IsMatch(Code ?? "", @"\A[A-Za-z0-9_-]{1,120}\z") ||
            Regex.IsMatch(Code, @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase))
            throw new Exception("Штрихкод: введите цифры, латинские буквы, дефис или _ (до 120 знаков).");
        if (Fields.Any(x=>x==null || x.Any(Char.IsControl) || x.Length>200))
            throw new Exception("Поля товара: одна строка до 200 символов.");
    }
    public bool Matches(string query) {
        return query.Split(new[]{' ','\t'},StringSplitOptions.RemoveEmptyEntries)
            .All(q=>Fields.Any(f=>f.IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0));
    }
}
public class Format {
    public string Name="", Folder="";
    public override string ToString(){return Name;}
}
public class Catalog {
    public List<Product> Items=new List<Product>();
    public List<Format> Formats=new List<Format>();
    public string Exe="", Printer="", Size="";

    public static Catalog Load(string path){
        if(!File.Exists(path))return new Catalog();
        using(var s=File.OpenRead(path)){
            var c=(Catalog)new XmlSerializer(typeof(Catalog)).Deserialize(s);
            c.Validate(); return c;
        }
    }
    public void Validate(){
        var codes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in Items){
            p.Validate();
            if(!codes.Add(p.Code))throw new Exception("Штрихкод уже есть в каталоге: "+p.Code);
        }
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var f in Formats)
            if(String.IsNullOrWhiteSpace(f.Name)||!names.Add(f.Name)||String.IsNullOrWhiteSpace(f.Folder))
                throw new Exception("Для каждого размера укажите уникальное название и папку.");
    }
    public void Save(string path){
        Validate();
        var temp=path+".new";
        using(var s=File.Create(temp)){new XmlSerializer(typeof(Catalog)).Serialize(s,this);s.Flush(true);}
        if(File.Exists(path))File.Replace(temp,path,path+".bak");else File.Move(temp,path);
    }
    public Catalog Copy(){
        var copy=(Catalog)MemberwiseClone();
        copy.Items=new List<Product>(Items); copy.Formats=new List<Format>(Formats); return copy;
    }
}
public static class Csv {
    static List<string> Fields(string s,char sep){
        var result=new List<string>();var b=new StringBuilder();bool quoted=false,closed=false;
        for(int i=0;i<s.Length;i++){
            char ch=s[i];
            if(quoted){
                if(ch!='"')b.Append(ch);
                else if(i+1<s.Length && s[i+1]=='"'){b.Append(ch);i++;}
                else {quoted=false;closed=true;}
            } else if(ch==sep){result.Add(b.ToString().Trim());b.Clear();closed=false;}
            else if(closed && Char.IsWhiteSpace(ch))continue;
            else if(ch=='"' && b.Length==0 && !closed)quoted=true;
            else if(ch=='"'||closed)throw new Exception("Проверьте кавычки.");
            else b.Append(ch);
        }
        if(quoted)throw new Exception("Не закрыты кавычки.");
        result.Add(b.ToString().Trim());return result;
    }
    public static List<Product> Read(string path, List<Product> existing){
        int skipped;
        return Read(path,existing,out skipped);
    }
    public static List<Product> Read(string path, List<Product> existing,out int skipped){
        skipped=0;
        var bytes=File.ReadAllBytes(path);
        string data;
        try{data=new UTF8Encoding(false,true).GetString(bytes);}
        catch(DecoderFallbackException){data=Encoding.GetEncoding(1251).GetString(bytes);}
        var lines=data.TrimStart(new char[]{'\uFEFF'}).Replace("\r\n","\n").Replace('\r','\n').Split('\n');
        var sep=lines[0].Contains(";")?';':lines[0].Contains("\t")?'\t':',';
        var head=Fields(lines[0].ToLowerInvariant(),sep);
        int a=head.FindIndex(x=>x=="sku"||x=="артикул"),b=head.FindIndex(x=>x=="barcode"||x=="штрихкод"||x=="шк"||x=="штрих-код"),
            m=head.FindIndex(x=>x=="model"||x=="модель"),c=head.FindIndex(x=>x=="color"||x=="цвет"), n=head.FindIndex(x=>x=="name"||x=="title"||x=="наименование"||x=="название"), ct=head.FindIndex(x=>x=="category"||x=="категория"), sc=head.FindIndex(x=>x=="subcategory"||x=="sub_category"||x=="подкатегория");
        if(a<0||b<0)throw new Exception("Нужны заголовки: Артикул;Штрихкод;Модель;Цвет;Наименование");
        var codes=new HashSet<string>(existing.Select(p=>p.Code),StringComparer.OrdinalIgnoreCase);
        var added=new List<Product>();
        for(int i=1;i<lines.Length;i++){
            if(String.IsNullOrWhiteSpace(lines[i]))continue;
            try {
                var f=Fields(lines[i],sep);
                if(b<f.Count && codes.Contains(f[b])){skipped++;continue;}
                if(f.Count!=head.Count)throw new Exception("Число столбцов не совпадает с заголовком.");
                var p=new Product{Sku=f[a],Code=f[b],Model=m<0?"":f[m],Color=c<0?"":f[c],Name=n<0?"":f[n], Category=ct<0?"":f[ct], Subcategory=sc<0?"":f[sc]};
                p.Validate();
                if(!codes.Add(p.Code))throw new Exception("Повтор штрихкода "+p.Code+" в файле или каталоге.");
                added.Add(p);
            } catch(Exception e){throw new Exception("Строка "+(i+1)+": "+e.Message);}
        }
        if(added.Count==0&&skipped==0)throw new Exception("Нет товаров для добавления.");
        return added;
    }
}
public class Job {
    public string FilePath;
    public ProcessStartInfo Start;
    public static string FindTemplate(Product p,Format format){
        p.Validate();
        if(format==null || !Directory.Exists(format.Folder) || !Path.IsPathRooted(format.Folder))
            throw new Exception("Выберите доступную папку для этого размера в настройках.");
        string root=Path.GetFullPath(format.Folder).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        root+=Path.DirectorySeparatorChar;
        string name=p.Code+".btw";
        var hits=new List<string>();
        var pending=new Stack<string>();
        pending.Push(root);
        while(pending.Count>0){
            string dir=pending.Pop();
            try{
                if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0){
                    if(dir==root)throw new IOException("Папка размера является ссылкой.");
                    continue;
                }
                foreach(var f in Directory.EnumerateFiles(dir)){
                    if(String.Equals(Path.GetFileName(f),name,StringComparison.OrdinalIgnoreCase) &&
                       (File.GetAttributes(f)&FileAttributes.ReparsePoint)==0)hits.Add(f);
                }
                foreach(var child in Directory.EnumerateDirectories(dir))pending.Push(child);
            }catch(IOException e){throw new IOException("Не удалось проверить папку макетов:\n"+dir+"\n"+e.Message,e);}
             catch(UnauthorizedAccessException e){throw new IOException("Нет доступа к папке макетов:\n"+dir,e);}
        }
        if(hits.Count==0)throw new Exception("Не найден макет "+name+" в папке размера и её подпапках:\n"+root);
        if(hits.Count>1)throw new Exception("Найдено несколько макетов "+name+". Оставьте один в папке размера:\n\n"+
            String.Join("\n",hits.OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).Take(12).Select(f=>f.Substring(root.Length)))+
            (hits.Count>12?"\nВсего совпадений: "+hits.Count:""));
        string file=hits[0];
        if(new FileInfo(file).Length==0)throw new Exception("Макет пуст: "+file);
        return file;
    }
    static string Quote(string s){
        if(String.IsNullOrWhiteSpace(s)||s.Contains("\"")||s.Any(Char.IsControl)||s.EndsWith("\\")||s.Contains(" /"))
            throw new Exception("Недопустимый путь или имя принтера.");
        return "\""+s+"\"";
    }
    public static Job Build(Catalog c,Product p,Format f,int n,string printer){
        if(p==null)throw new Exception("Выберите товар.");
        if(n<1||n>9999)throw new Exception("Укажите от 1 до 9999 копий.");
        string file=FindTemplate(p,f);
        if(!File.Exists(c.Exe)||!Path.IsPathRooted(c.Exe)||!Path.GetFileName(c.Exe).Equals("bartend.exe",StringComparison.OrdinalIgnoreCase))
            throw new Exception("Макет найден:\n"+file+"\n\nВ настройках укажите путь к bartend.exe.");
        string args="/RUN /AF="+Quote(file)+(printer==""?"":" /PRN="+Quote(printer))+" /C="+n.ToString(CultureInfo.InvariantCulture)+" /P /X";
        return new Job{FilePath=file,Start=new ProcessStartInfo(Path.GetFullPath(c.Exe),args){
            UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(Path.GetFullPath(c.Exe))}};
    }
}
}

