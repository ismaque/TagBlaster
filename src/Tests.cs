using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
namespace TagBlaster {
class Tests {
    static int checks;
    static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("OK "+name);checks++;}
    static void Reject(Action a,string name){try{a();}catch{Check(true,name);return;}Check(false,name);}
    static System.Diagnostics.Process Fake(int code){
        bool win=Environment.OSVersion.Platform==PlatformID.Win32NT;
        return System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(win?"cmd.exe":"/bin/sh",
            win?"/d /c exit "+code:"-c \"exit "+code+"\""){UseShellExecute=false,CreateNoWindow=true});
    }
    static void Wait(Desk w){
        for(int i=0;i<300 && w.Busy;i++){Application.DoEvents();System.Threading.Thread.Sleep(10);}
        Check(!w.Busy,"print process completed");
    }
    [STAThread] static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var dir=Path.Combine(Path.GetTempPath(),"Тест этикеток "+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            var path=Path.Combine(dir,"catalog.xml");
            var csv=Path.Combine(dir,"products.csv");
            var c=new Catalog{Formats=Setup.Map(dir),Exe=Path.Combine(dir,"bartend.exe")};
            File.WriteAllText(c.Exe,"not executable");
            foreach(var f in c.Formats)Directory.CreateDirectory(f.Folder);
            File.WriteAllText(csv,"Артикул;Штрихкод;Модель;Цвет\r\nDEMO-BLK;001234;\"Сумка; DEMO\";Чёрный\r\nDEMO-BLU;001235;DEMO;Синий",Encoding.UTF8);
            c.Items=Csv.Read(csv,c.Items);
            var p=c.Items[0];
            Check(p.Code=="001234"&&p.Model=="Сумка; DEMO","CSV, zeroes, quoted delimiter");
            int skipped;
            Check(Csv.Read(csv,c.Items,out skipped).Count==0&&skipped==2,"all duplicates silently skipped");
            File.WriteAllText(csv,"SKU;Barcode;Name\n;001234\nNEW;000900;First name\n;000900;Ignored");
            var unique=Csv.Read(csv,c.Items,out skipped);
            Check(unique.Count==1&&skipped==2&&unique[0].Name=="First name","overlap and same CSV: first wins, ignore invalid duplicate payload");
            File.AppendAllText(csv,"\nBROKEN;000901");
            Reject(()=>Csv.Read(csv,c.Items),"real malformed row still rejected");
            File.WriteAllText(csv,"SKU,Barcode,Model,Color\nA,123,Тест,Белый",Encoding.GetEncoding(1251));
            Check(Csv.Read(csv,c.Items)[0].Color=="Белый"&&Csv.Read(csv,c.Items)[0].Name=="","legacy Windows-1251");
            File.WriteAllText(csv,"Наименование;Цвет;Штрихкод;Артикул;Модель\nНовая сумка;Серый;000555;NEW;Новая модель",Encoding.UTF8);
            var imported=Csv.Read(csv,c.Items)[0];
            Check(imported.Name=="Новая сумка"&&imported.Code=="000555"&&imported.Model=="Новая модель","new Russian CSV, arbitrary order");
            File.WriteAllText(csv,"SKU,Barcode,Title\nN,000444,New bag");
            Check(Csv.Read(csv,c.Items)[0].Name=="New bag","English alias");
            c.Items[0].Name="Дорожная сумка";
            c.Items[0].Category="Сумки";c.Items[0].Subcategory="Дорожные";
            c.Items[1].Category="Чехлы";c.Items[1].Subcategory="Малые";
            File.WriteAllText(csv,"SKU,Barcode,Category,Subcategory\nA,000777,Сумки,Дорожные");
            var grouped=Csv.Read(csv,c.Items)[0];
            Check(grouped.Category=="Сумки"&&grouped.Subcategory=="Дорожные","CSV category and subcategory");
            c.Save(path);c.Save(path);
            Check(Catalog.Load(path).Items[0].Code=="001234"&&File.Exists(path+".bak"),"XML roundtrip + backup");
            Check(p.Matches("чёрН dem")&&!p.Matches("синий"),"multiword Cyrillic search");
            Reject(()=>new Product{Sku="x",Code="../x"}.Validate(),"path traversal");
            var f0=c.Formats[0];var f1=c.Formats[1];
            File.WriteAllText(Path.Combine(f0.Folder,"x001234.btw"),"test");
            Reject(()=>Job.Build(c,p,f0,1,""),"no substring fallback");
            string file=Path.Combine(f1.Folder,"001234.btw");
            File.WriteAllText(file,"placeholder");
            var j=Job.Build(c,p,f1,55,"Тест & тест");
            Check(!j.Start.UseShellExecute&&j.Start.Arguments=="/RUN /AF=\""+file+"\" /PRN=\"Тест & тест\" /C=55 /P /X","arguments, printer, shell off");
            Reject(()=>Job.Build(c,p,f1,1,"\" /P"),"reject quote");
            Reject(()=>Job.Build(c,p,f1,0,""),"reject zero");
            Reject(()=>Job.Build(c,p,f1,10000,""),"reject overflow");
            Check(Job.FindTemplate(p,f1)==file,"direct file");
            var nested=Path.Combine(f1.Folder,"DEMO-GROUP");Directory.CreateDirectory(nested);
            var nestedFile=Path.Combine(nested,Path.GetFileName(file));
            File.Copy(file,nestedFile);
            Reject(()=>Job.FindTemplate(p,f1),"duplicate direct and nested");
            File.Move(file,Path.Combine(f0.Folder,Path.GetFileName(file)));
            Check(Job.FindTemplate(p,f1)==nestedFile,"nested file and other size ignored");
            Reject(()=>Job.FindTemplate(c.Items[1],f1),"missing in all subfolders");
            file=nestedFile;
            File.WriteAllText(path,System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path),@"<LastPrintedUtc>[^<]*</LastPrintedUtc>",""));
            using(var w=new Desk(path)){
                w.Show();Application.DoEvents();
                Check(w.grid.Rows.Count==2,"shown catalog");
                Check(w.Text.StartsWith("TagBlaster"),"window title");
                Check(w.Controls.OfType<Button>().Any(b=>b.Text=="О программе"),"About button visible");
                using(var about=new About()){
                    about.Show(w);Application.DoEvents();
                    Check(about.Visible&&about.Controls.OfType<Label>().Any(l=>l.Text=="Программа разработана SOLIPS TECH"),"About exact credit");
                    Check(about.Controls.OfType<Label>().Any(l=>l.Text.Contains("1.0.6")),"About version");
                    about.Close();
                }
                w.facets[0].SelectedItem="Чехлы";
                Check(w.grid.Rows.Count==1&&w.Current==null&&!w.facets[1].Items.Contains("Дорожные"),"category filters, scopes subcategories, clears stale selection");
                w.facets[1].SelectedItem="Малые";w.facets[2].SelectedItem="DEMO";w.facets[3].SelectedItem="Чёрный";
                Check(w.grid.Rows.Count==0,"combined facets");
                w.facets[3].SelectedItem="Синий";w.search.Text="дорожная";
                Check(w.grid.Rows.Count==0,"text combined with facets");
                w.ResetFilters();
                Check(w.grid.Rows.Count==1&&w.search.Text=="дорожная","reset preserves query");
                w.search.Text="";w.search.Text="дорожная";Application.DoEvents();
                Check(w.grid.Rows.Count==1&&w.Current.Name=="Дорожная сумка"&&(string)w.grid.Rows[0].Cells[4].Value=="Дорожная сумка","GUI name search and column");
                w.search.Text="demo чёр";Application.DoEvents();
                Check(w.Current.Code=="001234"&&w.grid.Rows.Count==1,"GUI search");
                w.size.SelectedIndex=1;w.copies.Text="10000";Reject(()=>w.Prepare(),"GUI rejects 10000 without clamping");w.copies.Text="7";Application.DoEvents();
                Check(w.Prepare().Start.Arguments=="/RUN /AF=\""+file+"\" /C=7 /P /X","GUI prepare, template printer");
                Check(Catalog.Load(path).Items.All(x=>x.LastPrintedUtc==default(DateTime)),"preview does not record history");
                w.Track(Fake(7),w.Current.Code);Wait(w);
                Check(Catalog.Load(path).Items.All(x=>x.LastPrintedUtc==default(DateTime)),"nonzero exit not recorded");
                w.search.Text="blu";Application.DoEvents();w.Track(Fake(0),w.Current.Code);Wait(w);
                Check(w.search.Text=="blu"&&w.Current.Code=="001235","retains search and selection");
                w.search.Text="";Application.DoEvents();
                Check((string)w.grid.Rows[0].Cells[1].Value=="001235","printed above unprinted");
                w.sort.SelectedIndex=1;Application.DoEvents();
                Check((string)w.grid.Rows[0].Cells[1].Value=="001234","article sort");
                w.sort.SelectedIndex=0;Application.DoEvents();
                w.search.Text="nothing";Application.DoEvents();
                Check(w.Current==null,"no stale selection");Reject(()=>w.Prepare(),"no stale job");
                w.search.Text="";w.Close();
            }
            Check(Catalog.Load(path).Size=="58x40","size persists");
            using(var reopened=new Desk(path)){
                reopened.Show();Application.DoEvents();
                Check((string)reopened.grid.Rows[0].Cells[1].Value=="001235","history survives restart");
                reopened.Close();
            }
            using(var d=new ProductForm(null,c)){
                d.Show();Application.DoEvents();
                var input=d.Controls.OfType<TextBox>().ToList();
                input[0].Text="TEST";input[1].Text="00012";input[4].Text="Тестовое наименование";d.AcceptButton.PerformClick();
                Check(d.Value.Code=="00012"&&d.Value.Name=="Тестовое наименование","add product dialog");
            }
            var unchanged=Catalog.Load(path);
            File.WriteAllText(csv,"SKU,Barcode\nEXISTING,001235");
            var oldTime=unchanged.Items[1].LastPrintedUtc;
            Check(Csv.Read(csv,unchanged.Items,out skipped).Count==0&&skipped==1,"legacy duplicate cannot replace product");
            using(var importer=new Desk(path)){
                importer.Show();Application.DoEvents();
                var prompted=false;
                importer.ImportCsv(csv,rows=>{prompted=true;return true;});
                Check(!prompted&&importer.grid.Rows.Count==2,"duplicates-only GUI import has no popup or change");
                File.WriteAllText(csv,"SKU,Barcode,Name\nEXISTING,001235,Replace attempt\nFRESH,000902,New product\nREPEATED,000902,Ignore");
                importer.ImportCsv(csv,rows=>rows.Count==1);
                var afterImport=Catalog.Load(path);
                Check(afterImport.Items.Count==3&&afterImport.Items.Single(x=>x.Code=="000902").Name=="New product"&&
                      afterImport.Items.Single(x=>x.Code=="001235").LastPrintedUtc==oldTime,"GUI import saves one, preserves history");
                importer.Close();
            }
            Check(oldTime!=default(DateTime)&&unchanged.Items[1].LastPrintedUtc==oldTime&&unchanged.Items[0].Name=="Дорожная сумка","name and history preserved");
            File.WriteAllText(path,System.Text.RegularExpressions.Regex.Replace(File.ReadAllText(path),@"<Name>Дорожная сумка</Name>|<Name />",""));
            Check(Catalog.Load(path).Items[0].Name==""&&Catalog.Load(path).Items[1].LastPrintedUtc==oldTime,"old XML without product names");
            using(var d=new Setup(c)){
                d.Show();Application.DoEvents();d.AcceptButton.PerformClick();
                Check(d.Result.Formats[1].Folder==f1.Folder,"settings dialog");
            }
            Console.WriteLine(checks+" passed; no BarTender process started.");
        }finally{Directory.Delete(dir,true);}
    }
}
}

