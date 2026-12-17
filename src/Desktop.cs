using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using System.Threading;
using System.Collections.Generic;

[assembly: System.Reflection.AssemblyTitle("TagBlaster")]
[assembly: System.Reflection.AssemblyProduct("TagBlaster")]
[assembly: System.Reflection.AssemblyCompany("SOLIPS TECH")]
[assembly: System.Reflection.AssemblyVersion("1.0.6.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.7.2")]
namespace TagBlaster {
class Window : Form {
    protected static readonly Color Ink=Color.FromArgb(25,41,61), Teal=Color.FromArgb(0,115,102), Pale=Color.FromArgb(240,245,248);
    public Window(string title,int width,int height){
        Text=title;Font=new Font("Segoe UI",10);BackColor=Pale;ForeColor=Ink;
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(width,height);FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=false;StartPosition=FormStartPosition.CenterParent;
        try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
    }
    protected T Add<T>(T c,int x,int y,int w,int h) where T:Control {
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    protected Label LabelAt(string text,int x,int y,int w,int h=25,float size=10,bool bold=false){
        return Add(new Label{Text=text,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font(Font.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular)},x,y,w,h);
    }
    protected Button Btn(string text,int x,int y,int w,Action action,bool primary=false,int h=36){
        var b=Add(new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
            BackColor=primary?Teal:Color.White,ForeColor=primary?Color.White:Ink},x,y,w,h);
        b.FlatAppearance.BorderSize=0;b.Click+=delegate{Try(action);};return b;
    }
    protected TextBox Input(string s,int x,int y,int w){
        return Add(new TextBox{Text=s,MaxLength=500},x,y,w,28);
    }
    protected void Try(Action a){try{a();}catch(Exception e){MessageBox.Show(this,e.Message,"Этикетки",MessageBoxButtons.OK,MessageBoxIcon.Warning);}}
    protected bool Yes(string s,string caption){
        return MessageBox.Show(this,s,caption,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    protected void Cancel(int x,int y){var b=Btn("Отмена",x,y,125,delegate{Close();});b.DialogResult=DialogResult.Cancel;CancelButton=b;}
}
class ProductForm : Window {
    public Product Value;
    public ProductForm(Product old,Catalog c):base(old==null?"Добавить товар":"Изменить товар",460,547){
        var fields=(old??new Product()).Fields;var inputs=new TextBox[7];
        string[] titles={"Артикул *","Штрихкод *   /   как в имени файла, без .btw","Модель","Цвет","Наименование","Категория","Подкатегория"};
        for(int i=0;i<7;i++){LabelAt(titles[i],22,12+i*64,415);inputs[i]=Input(fields[i],22,39+i*64,415);inputs[i].MaxLength=200;}
        Cancel(172,489);
        AcceptButton=Btn("Сохранить",310,489,127,delegate{
            var p=new Product{Sku=inputs[0].Text.Trim(),Code=inputs[1].Text.Trim(),Model=inputs[2].Text.Trim(),Color=inputs[3].Text.Trim(),Name=inputs[4].Text.Trim(),Category=inputs[5].Text.Trim(),Subcategory=inputs[6].Text.Trim()};
            p.Validate();
            if(c.Items.Any(q=>q!=old&&q.Code.Equals(p.Code,StringComparison.OrdinalIgnoreCase)))throw new Exception("Этот штрихкод уже есть в каталоге.");
            Value=p;DialogResult=DialogResult.OK;
        },true);
    }
}
class Setup : Window {
    public Catalog Result;
    TextBox exe,root;
    public static readonly string[] Sizes={"20x30","58x40"};
    public static List<Format> Map(string folder){
        return Sizes.Select(size=>new Format{Name=size,Folder=Path.Combine(folder,size)}).ToList();
    }
    public static string Detect(){
        foreach(string key in new[]{"ProgramW6432","ProgramFiles","ProgramFiles(x86)"})
            foreach(string sub in new[]{@"Seagull\BarTender Suite\bartend.exe",@"Seagull\BarTender 2022\bartend.exe",@"Seagull\BarTender 2021\bartend.exe",@"Seagull\BarTender 2019\bartend.exe"}){
                string dir=Environment.GetEnvironmentVariable(key);
                if(!String.IsNullOrEmpty(dir)&&File.Exists(Path.Combine(dir,sub)))return Path.Combine(dir,sub);
            }
        return "";
    }
    public Setup(Catalog c):base("Настройки печати",650,375){
        LabelAt("Папка макетов",22,13,580,36,14,true);
        LabelAt("Выберите общую папку, внутри которой лежат обе папки размеров.",22,52,608);
        root=Input(c.Formats.Count==0?"":Path.GetDirectoryName(c.Formats[0].Folder),22,88,477);
        Btn("Выбрать…",509,84,119,delegate{
            using(var d=new FolderBrowserDialog{Description="Общая папка для 20x30 и 58x40",ShowNewFolderButton=false,SelectedPath=root.Text})
                if(d.ShowDialog(this)==DialogResult.OK)root.Text=d.SelectedPath;
        });
        var status=LabelAt("",22,124,610,44);
        Action refresh=delegate{
            string s=root.Text.Trim();
            status.Text=String.Join("      ",Sizes.Select(z=>z+"   "+(s!=""&&Directory.Exists(Path.Combine(s,z))?"найдена":"не найдена")));
        };
        root.TextChanged+=delegate{Try(refresh);};refresh();
        LabelAt("BarTender",22,173,550,31,14,true);
        LabelAt("Путь к установленной программе bartend.exe",22,208,608);
        exe=Input(c.Exe==""?Detect():c.Exe,22,242,477);
        Btn("Выбрать…",509,238,119,delegate{
            using(var d=new OpenFileDialog{Filter="BarTender|bartend.exe",Title="Где установлен BarTender?"})
                if(d.ShowDialog(this)==DialogResult.OK)exe.Text=d.FileName;
        });
        Cancel(362,313);
        AcceptButton=Btn("Сохранить",500,313,128,delegate{
            string s=root.Text.Trim().Trim(new char[]{'"'}),e=exe.Text.Trim().Trim(new char[]{'"'});
            if(!Directory.Exists(s)||!Path.IsPathRooted(s))throw new Exception("Укажите полный путь к общей папке макетов.");
            var list=Map(Path.GetFullPath(s));
            if(!list.Any(f=>Directory.Exists(f.Folder)))throw new Exception("Не найдены папки 20x30 или 58x40. Используйте латинскую x.");
            if(e!=""&&(!File.Exists(e)||!Path.GetFileName(e).Equals("bartend.exe",StringComparison.OrdinalIgnoreCase)||!Path.IsPathRooted(e)))
                throw new Exception("Укажите файл bartend.exe или оставьте поле пустым.");
            Result=c.Copy();Result.Exe=e;Result.Formats=list;DialogResult=DialogResult.OK;
        },true);
    }
}
class About : Window {
    internal const string Credit="Программа разработана SOLIPS TECH";
    public About():base("О программе",440,200){
        LabelAt("TagBlaster",22,13,390,38,19,true);
        LabelAt("Печать этикеток · версия "+typeof(About).Assembly.GetName().Version.ToString(3),22,55,390);
        LabelAt(Credit,22,91,390,26,10,true);
        var close=Btn("Закрыть",289,143,128,Close,true);
        close.DialogResult=DialogResult.OK;AcceptButton=CancelButton=close;
    }
}
class Desk : Window {
    readonly string path;
    Catalog catalog;
    internal TextBox search;
    internal DataGridView grid;
    internal ComboBox size,printer;
    internal TextBox copies;
    Label count,selection,detail,status;
    Button print,edit,delete;
    internal ComboBox sort;
    internal ComboBox[] facets=new ComboBox[4];
    bool loadingFacets;
    internal bool Busy {get {return active!=null;}}
    bool rebuilding;
    Process active;
    const string DefaultPrinter="По макету BarTender";
    ComboBox Combo(int y){
        var b=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,DropDownWidth=350},714,y,268,30);
        b.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        return b;
    }
    public Desk(string dataPath):base("TagBlaster · Печать этикеток 1.0.6",1008,592){
        path=dataPath;catalog=Catalog.Load(path);
        StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.Sizable;MaximizeBox=true;KeyPreview=true;
        MinimumSize=Size;
        LabelAt("TagBlaster",24,12,470,48,18,true);
        count=LabelAt("",496,22,185,29);
        Btn("Настройки печати",785,19,197,Configure).Anchor=AnchorStyles.Right|AnchorStyles.Top;
        LabelAt("Поиск по всем полям товара  ·  Ctrl+F",24,76,659);
        search=Input("",24,108,653);
        search.Font=new Font(Font.FontFamily,12);
        search.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
        Btn("+  Товар",24,155,128,delegate{Change(null);},true);
        edit=Btn("Изменить",162,155,122,delegate{Change(Current);});
        delete=Btn("Удалить",294,155,106,Remove);
        sort=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName="Порядок товаров",DropDownWidth=190},405,160,118,30);
        sort.Items.AddRange(new object[]{"Недавние","По артикулу"});sort.SelectedIndex=0;
        sort.SelectedIndexChanged+=delegate{Rebuild(Current,true);};
        Btn("Импорт CSV",532,155,145,Import).Anchor=AnchorStyles.Top|AnchorStyles.Right;
        string[] filters={"Категория","Подкатегория","Модель","Цвет"};
        for(int i=0;i<facets.Length;i++){
            int x=24+137*i;
            LabelAt(filters[i],x,200,132,20,9);
            facets[i]=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,
                AccessibleName=filters[i],DropDownWidth=210},x,221,126,27);
            facets[i].SelectedIndexChanged+=delegate(object sender,EventArgs e){
                if(loadingFacets)return;
                var current=Current;
                if(sender==facets[0])RefreshFacets();
                Rebuild(current,true,false);
            };
        }
        Btn("Сбросить",572,218,105,ResetFilters,false,30);
        grid=Add(new DataGridView{AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,ReadOnly=true,
            RowHeadersVisible=false,BackgroundColor=Color.White,BorderStyle=BorderStyle.None,MultiSelect=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,GridColor=Pale,EnableHeadersVisualStyles=false,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
            ColumnHeadersHeight=37},24,263,653,254);
        grid.Anchor=AnchorStyles.Left|AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Right;
        grid.RowTemplate.Height=34;
        grid.DefaultCellStyle.SelectionBackColor=Teal;grid.DefaultCellStyle.SelectionForeColor=Color.White;
        grid.ColumnHeadersDefaultCellStyle.BackColor=Ink;grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.White;
        foreach(var name in new[]{"Артикул","Штрихкод","Модель","Цвет","Наименование","Категория","Подкатегория"}){
            int i=grid.Columns.Add(name,name);grid.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;
            grid.Columns[i].HeaderCell.ToolTipText=name;
            grid.Columns[i].FillWeight=new[]{80,99,63,57,98,70,88}[i];
        }
        int start=Controls.Count;
        LabelAt("Печать",714,74,268,31,14,true);
        selection=LabelAt("",714,111,268,26,11,true);
        detail=LabelAt("",714,139,268,28);
        LabelAt("Размер этикетки, мм",714,188,268);
        size=Combo(217);
        LabelAt("Принтер",714,260,268);
        printer=Combo(289);
        LabelAt("Количество копий",714,332,268);
        copies=Add(new TextBox{Text="1",TextAlign=HorizontalAlignment.Center,Font=new Font(Font.FontFamily,13)},714,360,268,34);
        Btn("Проверить без печати",714,421,268,delegate{Submit(false);},false,40);
        print=Btn("Печатать",714,471,268,delegate{Submit(true);},true,46);
        for(int i=start;i<Controls.Count;i++)Controls[i].Anchor=AnchorStyles.Top|AnchorStyles.Right;
        var about=Btn("О программе",844,535,138,delegate{using(var window=new About())window.ShowDialog(this);});
        about.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;
        status=LabelAt("",24,531,808,43);
        status.Anchor=AnchorStyles.Left|AnchorStyles.Bottom|AnchorStyles.Right;
        status.ForeColor=Teal;
        printer.Items.Add(DefaultPrinter);
        try{foreach(string name in PrinterSettings.InstalledPrinters)printer.Items.Add(name);}catch{}
        printer.SelectedIndex=0;
        if(catalog.Printer!=""){
            if(!printer.Items.Contains(catalog.Printer))printer.Items.Add(catalog.Printer);
            printer.SelectedItem=catalog.Printer;
        }
        foreach(var s in Setup.Sizes)size.Items.Add(s);
        size.SelectedIndex=Math.Max(0,size.Items.IndexOf(catalog.Size));
        search.TextChanged+=delegate{Rebuild(null);};
        search.KeyDown+=delegate(object sender,KeyEventArgs e){
            if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Down){
                e.SuppressKeyPress=true;
                if(grid.Rows.Count==1){copies.Focus();copies.Select(0,copies.Text.Length);}
                else if(grid.Rows.Count>0)grid.Focus();
            }
        };
        grid.SelectionChanged+=delegate{if(!rebuilding)Selected();};
        grid.CellDoubleClick+=delegate(object s,DataGridViewCellEventArgs e){if(e.RowIndex>=0)Try(delegate{Change(Current);});};
        KeyDown+=delegate(object s,KeyEventArgs e){
            if(e.Control&&e.KeyCode==Keys.F){search.Focus();search.SelectAll();e.SuppressKeyPress=true;}
            if(e.KeyCode==Keys.Escape){search.Clear();search.Focus();e.SuppressKeyPress=true;}
        };
        Shown+=delegate{RefreshFacets();Rebuild(null);search.Focus();};
        FormClosing+=delegate(object s,FormClosingEventArgs e){
            if(active!=null&&!Yes("BarTender ещё работает. Закрыть только каталог? Это не отменит задание.","Выход")){e.Cancel=true;return;}
            if(catalog.Size!=size.Text||catalog.Printer!=Printer){
                try{SaveOptions();}catch(Exception ex){e.Cancel=!Yes(ex.Message+"\nВыйти без сохранения выбора?","Выход");}
            }
        };
        status.Text=catalog.Formats.Count==0?"Начните с «Настройки печати»: выберите папку с 20x30 и 58x40. Добавьте товар или импортируйте CSV.":"Выберите товар и проверьте макет перед первой печатью.";
    }
    internal Product Current{get{return grid.SelectedRows.Count==0?null:grid.SelectedRows[0].Tag as Product;}}
    string Printer{get{return printer.SelectedIndex==0?"":printer.Text;}}
    static readonly Func<Product,string>[] FacetValues={p=>p.Category,p=>p.Subcategory,p=>p.Model,p=>p.Color};
    string Filter(int i){return facets[i].SelectedIndex>0?facets[i].Text:"";}
    static bool Same(string a,string b){return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    internal void RefreshFacets(){
        loadingFacets=true;
        try{
            for(int i=0;i<facets.Length;i++){
                var c=facets[i];var previous=Filter(i);
                var source=catalog.Items.AsEnumerable();
                if(i==1 && Filter(0)!="")source=source.Where(p=>Same(p.Category,Filter(0)));
                var options=source.Select(FacetValues[i]).Where(x=>!String.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList();
                c.BeginUpdate();
                try{
                    c.Items.Clear();c.Items.Add("Все");c.Items.AddRange(options.Cast<object>().ToArray());
                    c.SelectedIndex=options.FindIndex(x=>Same(x,previous))+1;
                }finally{c.EndUpdate();}
            }
        }finally{loadingFacets=false;}
    }
    internal void ResetFilters(){
        var current=Current;
        loadingFacets=true;
        try{foreach(var c in facets)c.SelectedIndex=0;}
        finally{loadingFacets=false;}
        RefreshFacets();Rebuild(current,true,false);
    }
    internal void Rebuild(Product focus,bool keepCopies=false,bool autoSelect=true){
        string previousCopies=copies.Text;
        rebuilding=true;grid.SuspendLayout();
        try{
            grid.Rows.Clear();int index=-1;
            string q=search.Text.Trim();
            var results=catalog.Items.Where(p=>p.Matches(q)&&Enumerable.Range(0,facets.Length).All(i=>Filter(i)==""||Same(Filter(i),FacetValues[i](p))));
            var ordered=sort.SelectedIndex==1?results.OrderBy(p=>p.Sku):results.OrderByDescending(p=>p.LastPrintedUtc).ThenBy(p=>p.Sku);
            foreach(var p in ordered.ThenBy(p=>p.Code)){
                int i=grid.Rows.Add(p.Fields);grid.Rows[i].Tag=p;if(p==focus)index=i;
            }
            if(index<0&&autoSelect&&grid.Rows.Count>0)index=0;
            if(index>=0){grid.CurrentCell=grid.Rows[index].Cells[0];grid.Rows[index].Selected=true;}
            else{grid.CurrentCell=null;grid.ClearSelection();}
            count.Text="Найдено: "+grid.Rows.Count+" из "+catalog.Items.Count;
        }finally{grid.ResumeLayout();rebuilding=false;}
        Selected();
        if(keepCopies&&Current==focus)copies.Text=previousCopies;
    }
    void Selected(){
        Product p=Current;
        selection.Text=p==null?"Товар не выбран":p.Sku;
        detail.Text=p==null?"":p.Code;
        edit.Enabled=delete.Enabled=p!=null;
        print.Enabled=p!=null&&active==null;
        copies.Text="1";
    }
    internal void Commit(Catalog c){c.Save(path);catalog=c;}
    void SaveOptions(){
        var c=catalog.Copy();c.Printer=Printer;c.Size=size.Text;Commit(c);
    }
    void Configure(){
        using(var setup=new Setup(catalog))if(setup.ShowDialog(this)==DialogResult.OK){
            Commit(setup.Result);status.Text="Папки сохранены. Выберите товар и нажмите «Проверить без печати».";
        }
    }
    void Change(Product old){
        using(var d=new ProductForm(old,catalog))if(d.ShowDialog(this)==DialogResult.OK){
            var c=catalog.Copy();if(old!=null)c.Items.Remove(old);c.Items.Add(d.Value);
            if(old!=null)d.Value.LastPrintedUtc=old.LastPrintedUtc;
            Commit(c);RefreshFacets();search.Clear();Rebuild(d.Value,false,false);status.Text="Сохранено: "+d.Value.Sku;
        }
    }
    void Remove(){
        var p=Current;if(p==null||!Yes("Удалить из каталога "+p.Sku+" ("+p.Code+")?\nСам макет останется на диске.","Удаление товара"))return;
        var c=catalog.Copy();c.Items.Remove(p);Commit(c);RefreshFacets();Rebuild(null,false,false);status.Text="Товар удалён из каталога.";
    }
    void Import(){
        using(var d=new OpenFileDialog{Title="Добавить товары из CSV",Filter="CSV|*.csv;*.txt;*.tsv"})
            if(d.ShowDialog(this)==DialogResult.OK){
                ImportCsv(d.FileName, rows => Yes("Добавить товаров: "+rows.Count+"?\n\n"+String.Join("\n",rows.Take(5).Select(p=>p.Sku+"   /   "+p.Code))+"\n\nПроверьте начальные нули в штрихкодах.","Импорт CSV"));
            }
    }
    internal void ImportCsv(string file,Func<List<Product>,bool> confirm){
                int skipped;
                var rows=Csv.Read(file,catalog.Items,out skipped);
                var note=skipped>0?" Пропущено по штрихкоду: "+skipped+".":"";
                if(rows.Count==0){status.Text="Новых товаров нет."+note;return;}
                if(!confirm(rows))return;
                var c=catalog.Copy();c.Items.AddRange(rows);Commit(c);RefreshFacets();search.Clear();Rebuild(rows[0],false,false);status.Text="Добавлено товаров: "+rows.Count+"."+note;
    }
    internal Job Prepare(){
        if(catalog.Formats.Count==0)throw new Exception("Сначала выберите общую папку в настройках печати.");
        if(Printer!=""&&!PrinterSettings.InstalledPrinters.Cast<string>().Contains(Printer))throw new Exception("Принтер недоступен. Выберите другой.");
        int n;if(!System.Text.RegularExpressions.Regex.IsMatch(copies.Text,@"\A[0-9]{1,4}\z")||!Int32.TryParse(copies.Text,out n)||n<1||n>9999)throw new Exception("Введите целое число от 1 до 9999.");
        return Job.Build(catalog,Current,catalog.Formats.FirstOrDefault(f=>f.Name==size.Text),n,Printer);
    }
    void Submit(bool real){
        if(active!=null&&real)return;
        var job=Prepare();var p=Current;
        var info=p.Sku+"   /   "+p.Code+"\n"+(p.Name==""?"":p.Name+"\n")+p.Model+"   "+p.Color+"\n\n"+size.Text+" мм     •     Копий: "+copies.Text+"\nПринтер: "+printer.Text+"\n\n"+job.FilePath;
        if(!real){
            MessageBox.Show(this,info+"\n\nКоманда (не запускалась):\n\""+job.Start.FileName+"\" "+job.Start.Arguments+
                "\n\nПроверены пути и параметры, не содержимое .btw.","Проверка без печати",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        if(!Yes(info+"\n\nТолько для макетов на одну этикетку, без серий и выборки из базы.\nЗапустить печать?","Подтвердите задание"))return;
        SaveOptions();
        Track(Process.Start(job.Start),p.Code);
    }
    internal void Track(Process process,string code){
        if(process==null)throw new Exception("Нет подтверждения запуска BarTender. Проверьте очередь перед повтором.");
        active=process;
        print.Enabled=false;status.Text="BarTender запущен. Дождитесь завершения.";copies.Text="1";
        var timer=new System.Windows.Forms.Timer{Interval=300};
        FormClosedEventHandler cleanup=null;
        cleanup=delegate{
            timer.Stop();timer.Dispose();process.Dispose();
        };
        FormClosed+=cleanup;
        timer.Tick+=delegate{
            bool completed;
            try{
                if(!process.HasExited)return;
                completed=process.ExitCode==0;
                status.Text="BarTender завершился (код "+process.ExitCode+"). Проверьте очередь и результат.";
            }catch(Exception){
                completed=false;
                status.Text="Не удалось проверить завершение BarTender. Проверьте очередь и результат.";
            }
            FormClosed-=cleanup;
            cleanup(null,null);
            active=null;print.Enabled=Current!=null;
            if(!completed)return;
            var item=catalog.Items.FirstOrDefault(x=>String.Equals(x.Code,code,StringComparison.OrdinalIgnoreCase));
            if(item==null)return;
            var before=item.LastPrintedUtc;
            try{
                item.LastPrintedUtc=DateTime.UtcNow;
                Commit(catalog);
                Rebuild(Current,true);
            }catch(Exception){
                item.LastPrintedUtc=before;
                status.Text="BarTender завершился, но не удалось сохранить историю печати.";
            }
        };
        timer.Start();
    }
}
static class Program {
    [STAThread] public static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TagBlaster");
            Directory.CreateDirectory(folder);
            using(var guard=File.Open(Path.Combine(folder,"app.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            using(var form=new Desk(Path.Combine(folder,"catalog.xml"))) Application.Run(form);
        }catch(Exception e){MessageBox.Show("Не удалось открыть каталог. Убедитесь, что приложение не запущено дважды.\n"+e.Message,"TagBlaster");}
    }
}
}

