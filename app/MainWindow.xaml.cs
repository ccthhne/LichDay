using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace LichDay;

public partial class MainWindow : Window
{
    readonly Store store;
    DateOnly month;
    static readonly CultureInfo Vi=CultureInfo.GetCultureInfo("vi-VN");
    static string Money(long value)=>value.ToString("N0",Vi)+"đ";
    static Brush ColorOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;

    [STAThread] public static void Main(string[] args)
    {
        if(args.Length>0 && args[0]=="--apply"){Updates.Apply(args);return;}
        using var mutex=new System.Threading.Mutex(true,@"Local\LichDay-6bb386ca",out bool first);
        if(!first){MessageBox.Show("Lịch dạy đang mở.","Lịch dạy");return;}
        try
        {
            var app=new Application();
            var legacy=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LichDay","lich.db");
            var store=Store.Portable(Updates.Root,legacy,()=>MessageBox.Show(
                "Tìm thấy lịch dạy cũ. Sao chép dữ liệu vào thư mục Data bên cạnh phần mềm? Dữ liệu cũ vẫn được giữ nguyên.",
                "Lịch dạy Portable",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes);
            var window=new MainWindow(store);
            window.ContentRendered+=(_,_)=>Updates.Ready(args);
            app.Run(window);
        }
        catch(Exception ex){MessageBox.Show(ex.Message,"Lịch dạy");}
    }
    public MainWindow(Store data)
    {
        store=data;
        InitializeComponent();
        Display(DateOnly.FromDateTime(DateTime.Today));
        var last=DateTime.Today;
        var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMinutes(1)};
        timer.Tick+=(_,_)=>{
            if(last==DateTime.Today)return;
            last=DateTime.Today;
            Run(this,()=>Display(month));
        };
        Closed+=(_,_)=>timer.Stop();
        timer.Start();
    }
    void Previous(object s,RoutedEventArgs e){if(month.Year>2) Display(month.AddMonths(-1));}
    void Next(object s,RoutedEventArgs e){if(month.Year<9998) Display(month.AddMonths(1));}
    void Today(object s,RoutedEventArgs e)=>Display(DateOnly.FromDateTime(DateTime.Today));
    public void Display(DateOnly date)
    {
        var rows=store.Read();
        month=new DateOnly(date.Year,date.Month,1);
        Month.Text="Tháng "+month.ToString("MM/yyyy",Vi);
        var offset=((int)month.DayOfWeek+6)%7;
        var start=month.AddDays(-offset);
        var weeks=(offset+DateTime.DaysInMonth(month.Year,month.Month)+6)/7;
        Cells.Children.Clear();
        Cells.Rows=weeks;
        for(int i=0;i<weeks*7;i++)
        {
            var day=start.AddDays(i);
            bool outside=day.Month!=month.Month;
            bool saved=rows.TryGetValue(day,out var note);
            bool today=day==DateOnly.FromDateTime(DateTime.Today);
            var grid=new Grid();
            var number=new TextBlock{Text=day.Day.ToString(),FontWeight=today?FontWeights.Bold:FontWeights.Normal,
                Foreground=ColorOf(outside?"#917B87":day.DayOfWeek==DayOfWeek.Sunday?"#B04347":"#542F40")};
            grid.Children.Add(number);
            if(saved)
            {
                var description=new TextBlock{Text=note!.ReplaceLineEndings(" "),TextTrimming=TextTrimming.CharacterEllipsis,
                    FontSize=12,VerticalAlignment=VerticalAlignment.Center,Foreground=ColorOf("#735267")};
                grid.Children.Add(description);
                grid.SizeChanged+=(_,_)=>description.Visibility=grid.ActualHeight<55?Visibility.Collapsed:Visibility.Visible;
                grid.Children.Add(new TextBlock{Text=Money(Store.Fee),FontSize=13,FontWeight=FontWeights.SemiBold,
                    Foreground=ColorOf(outside?"#987B82":"#A64732"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Bottom});
            }
            var cell=new Button{Content=grid,Margin=new Thickness(.5),Padding=new Thickness(6,3,6,3),
                HorizontalContentAlignment=HorizontalAlignment.Stretch,VerticalContentAlignment=VerticalAlignment.Stretch,
                Background=ColorOf(outside?"#F2EBEF":saved?"#FFE5F0":"#FFFFFF")};
            if(!string.IsNullOrEmpty(note)) cell.ToolTip=note;
            System.Windows.Automation.AutomationProperties.SetName(cell,day.ToString("dd/MM/yyyy",Vi)+(saved?" • Đã dạy":""));
            cell.Click+=(_,_)=>Edit(day,note);
            Cells.Children.Add(new Border{Child=cell,BorderBrush=ColorOf("#C44880"),BorderThickness=new Thickness(today?2:0)});
        }
        var total=Store.Total(rows,month);
        Count.Text=$"{total/Store.Fee} buổi";
        Revenue.Text=Money(total);
        All.Text=Money(Store.Total(rows));
    }

    Window Dialog(string heading,out StackPanel body)
    {
        body=new StackPanel{Margin=new Thickness(22)};
        body.Children.Add(new TextBlock{Text=heading,FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,14)});
        var dialog=new Window{Owner=this,Title="Lịch dạy",Width=430,SizeToContent=SizeToContent.Height,Content=body,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
            Background=Background,Foreground=Foreground,FontSize=15};
        dialog.Resources.MergedDictionaries.Add(Resources);
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape)dialog.Close();};
        return dialog;
    }
    static void Run(Window parent,Action action)
    {
        try{action();}
        catch(Exception ex){MessageBox.Show(parent,ex.Message,"Không thể thực hiện",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    static void Add(Window dialog,Panel row,string text,Action action,bool primary=false)
    {
        var button=new Button{Content=text,Margin=new Thickness(4,8,0,0)};
        if(primary){button.Background=ColorOf("#A7376A");button.Foreground=Brushes.White;}
        button.Click+=(_,_)=>Run(dialog,action);
        row.Children.Add(button);
    }
    static bool Confirm(Window dialog,string question)=>MessageBox.Show(dialog,question,"Lịch dạy",MessageBoxButton.YesNo,
        MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    void Edit(DateOnly day,string? note)
    {
        var dialog=Dialog((note==null?"Ghi buổi dạy":"Sửa buổi dạy")+"  ·  "+day.ToString("dd/MM/yyyy",Vi),out var body);
        body.Children.Add(new TextBlock{Text="Nội dung buổi học (không bắt buộc)"});
        var box=new TextBox{Text=note??"",AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,Height=115,Padding=new Thickness(8),
            Margin=new Thickness(0,6,0,12),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,BorderBrush=ColorOf("#DDB2C5")};
        body.Children.Add(box);
        body.Children.Add(new TextBlock{Text="Tiền buổi học:  "+Money(Store.Fee),FontWeight=FontWeights.SemiBold});
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        body.Children.Add(row);
        if(note!=null)Add(dialog,row,"Xóa buổi",()=>{
            if(!Confirm(dialog,"Xóa buổi dạy và ghi chú của ngày này?"))return;
            store.Delete(day);Display(day);dialog.Close();
        });
        Add(dialog,row,"Hủy",dialog.Close);
        Add(dialog,row,"Lưu buổi",()=>{store.Save(day,box.Text);Display(day);dialog.Close();},true);
        dialog.Loaded+=(_,_)=>box.Focus();
        dialog.ShowDialog();
    }
    void About(object s,RoutedEventArgs e)
    {
        var dialog=Dialog("Phần mềm điểm danh lịch học",out var body);
        var version=typeof(MainWindow).Assembly.GetName().Version!.ToString(3);
        body.Children.Add(new TextBlock{Text="Phiên bản: "+version});
        Add(dialog,body,"Đóng",dialog.Close);
        dialog.ShowDialog();
    }
    void Settings(object s,RoutedEventArgs e)
    {
        var dialog=Dialog("Cài đặt",out var body);
        foreach(var (folder,title) in new[]{(Environment.SpecialFolder.Startup,"Khởi động cùng Windows"),
            (Environment.SpecialFolder.DesktopDirectory,"Biểu tượng trên desktop")})
        {
            var path=Shortcuts.Location(folder);
            var toggle=new CheckBox{Content=title,IsChecked=File.Exists(path),Margin=new Thickness(0,7,0,9)};
            toggle.Click+=(_,_)=>{
                Run(dialog,()=>Shortcuts.Set(path,toggle.IsChecked==true));
                toggle.IsChecked=File.Exists(path);
            };
            body.Children.Add(toggle);
        }
        body.Children.Add(new Separator());
        var check=new Button{Content="Kiểm tra cập nhật",Margin=new Thickness(4,8,0,0)};
        body.Children.Add(check);
        var vault=new TokenVault("LichDay:github.com/ccthhne/LichDay");
        Add(dialog,body,"Quên token cập nhật trên máy này",()=>{
            vault.Clear();
            MessageBox.Show(dialog,"Đã xóa thông tin đăng nhập của Lịch dạy trên máy này.","Lịch dạy");
        });
        check.Click+=async (_,_)=>{
            string? token;
            try{token=vault.Read();}
            catch(Exception ex){MessageBox.Show(dialog,ex.Message,"Windows Credential Manager");return;}
            if(string.IsNullOrEmpty(token) && !File.Exists(PrivateFeed.CliPath)){
                var setup=Dialog("Cập nhật từ GitHub riêng tư",out var panel);
                setup.Owner=dialog;
                panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Text="Người được mời: cài GitHub CLI và đăng nhập bằng gh auth login, rồi kiểm tra lại.\n\nChủ kho: có thể dùng token chỉ đọc Contents của ccthhne/LichDay. Không chia sẻ token."});
                var password=new PasswordBox{Padding=new Thickness(6),MaxLength=1000,Margin=new Thickness(0,8,0,8)};
                panel.Children.Add(password);
                var remember=new CheckBox{Content="Lưu trong Windows Credential Manager"};
                panel.Children.Add(remember);
                Add(setup,panel,"Kiểm tra",()=>{
                    token=password.Password.Trim();
                    password.Clear();
                    if(!token.StartsWith("github_pat_",StringComparison.Ordinal) || !token.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_'))
                        throw new InvalidDataException("Hãy dùng fine-grained token chỉ đọc cho kho Lịch dạy.");
                    if(remember.IsChecked==true)vault.Save(token);
                    setup.DialogResult=true;
                },true);
                if(setup.ShowDialog()!=true)return;
            }
            bool busy=true;
            System.ComponentModel.CancelEventHandler block=(_,ev)=>ev.Cancel=busy;
            dialog.Closing+=block;
            body.IsEnabled=false;
            try
            {
                if(await Updates.Check(token,text=>check.Content=text)){
                    busy=false;
                    dialog.Close();
                    Close();
                }else MessageBox.Show(dialog,"Bạn đang dùng phiên bản mới nhất.","Lịch dạy");
            }
            catch(Exception ex){MessageBox.Show(dialog,"Không thể cập nhật. Dữ liệu vẫn được giữ nguyên.\n"+ex.Message+
                "\nNếu token đã hết hạn, chọn Quên token rồi thử lại.","Lịch dạy");}
            finally{busy=false;dialog.Closing-=block;body.IsEnabled=true;check.Content="Kiểm tra cập nhật";}
        };
        Add(dialog,body,"Mở thư mục dữ liệu",()=>System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
            Path.Combine(Updates.Root,"Data")){UseShellExecute=true}));
        Add(dialog,body,"Xuất bản sao lưu JSON",()=>{
            var save=new SaveFileDialog{FileName=$"LichDay-{DateTime.Today:yyyy-MM-dd}.json",Filter="JSON|*.json"};
            if(save.ShowDialog(dialog)!=true)return;
            if(!save.FileName.EndsWith(".json",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Hãy chọn tệp .json");
            store.ExportTo(save.FileName);
            MessageBox.Show(dialog,"Đã xuất bản sao lưu.","Lịch dạy");
        });
        Add(dialog,body,"Khôi phục từ bản sao lưu",()=>{
            var open=new OpenFileDialog{Filter="JSON|*.json"};
            if(open.ShowDialog(dialog)!=true)return;
            var json=File.ReadAllText(open.FileName);
            var n=Store.Preview(json);
            if(!Confirm(dialog,$"Thay toàn bộ {store.Read().Count} buổi hiện tại bằng {n} buổi từ bản sao lưu?"))return;
            store.Restore(json);Display(month);
            MessageBox.Show(dialog,"Đã khôi phục dữ liệu.","Lịch dạy");
        });
        Add(dialog,body,"Đóng",dialog.Close,true);
        dialog.ShowDialog();
    }
}
