using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using TheRichScript_WinUI.Services;
using TheRichScript_WinUI.Controls;

namespace TheRichScript_WinUI.Views;

public sealed partial class AdminPage : Page
{
    private static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(25) };
    private readonly StackPanel rows = new() { Spacing = 12 };
    private readonly TextBlock status = Label("");
    private readonly TextBox search = new() { MaxLength=128 };
    private readonly DispatcherTimer expiry = new() { Interval = TimeSpan.FromMinutes(10) };
    private string? session;
    private int offset;
    private int generation;
    private bool busy;
    private readonly Uri root = new(App.GetService<ISettingsService>().Settings.ApiBaseUrl.TrimEnd('/') + "/admin/");

    public AdminPage()
    {
        InitializeComponent();
        SetupTools();
        SaveEditor.Click+=(_,_)=>{if(!busy && Drawer.IsPaneOpen)saveEditor?.Invoke();};
        Drawer.PaneOpened+=(_,_)=>{
            var first=Microsoft.UI.Xaml.Input.FocusManager.FindFirstFocusableElement(Editor) as Control;
            (first??CloseEditor).Focus(FocusState.Programmatic);
        };
        PreviewKeyDown+=(_,args)=>{
            if(args.Key==Windows.System.VirtualKey.Escape && Drawer.IsPaneOpen)
            {
                Drawer.IsPaneOpen=false;
                args.Handled=true;
            }
        };
        AdminNav.SelectionChanged += (_,args) =>
        {
            if (session == null || args.SelectedItem is not NavigationViewItem) return;
            if (busy)
            {
                if (section==AdminNav.MenuItems.OfType<NavigationViewItem>().ToList().IndexOf((NavigationViewItem)args.SelectedItem)) return;
                generation++;
                busy=false;
            }
            offset=0;
            search.Text=query="";
            rows.Children.Clear();
            LoadSection();
        };
        expiry.Tick += (_,_) => Lock();
        var window=App.MainWindowInstance as MainWindow;

        Loaded += (_,_) =>
        {
            if(window!=null)window.HamburgerToggleRequested+=TogglePane;
            Lock();
        };
        Unloaded += (_,_) =>
        {
            if(window!=null)window.HamburgerToggleRequested-=TogglePane;
            EndSession();

        };
    }

    private Action? saveEditor;
    private readonly WorkspaceEntrance entrance=new();
    private readonly StackPanel bodyPanel=new() {Spacing=12};
    private int displayedSection=-1;
    internal bool IsUnlocked => session!=null;

    internal void SignOut()
    {
        EndSession();
        App.GetService<IAuthService>().Logout();
        App.GetService<INavigationService>().NavigateRoot(typeof(LoginPage));
    }

    private void TogglePane()
    {
        if(session!=null && !Drawer.IsPaneOpen)AdminNav.IsPaneOpen=!AdminNav.IsPaneOpen;
    }

    private static TextBlock Label(string value) => new() { Text=value, TextWrapping=TextWrapping.Wrap };
    private static Button ActionButton(string title, Action click)
    {
        var button = new Button { Content=title };
        button.Click += (_,_) => click();
        return button;
    }

    private async Task<JsonElement> Request(string path, object? body=null)
    {
        if(root.Scheme!="https" && !root.IsLoopback) throw new InvalidOperationException();
        using var request=new HttpRequestMessage(body==null ? HttpMethod.Get : HttpMethod.Post,new Uri(root,path));
        request.Headers.Authorization=new("Bearer",App.GetService<IAuthService>().Token);
        if(session!=null) request.Headers.Add("X-Admin-Session",session);
        if(body!=null) request.Content=JsonContent.Create(body);
        using var result=await Http.SendAsync(request).ConfigureAwait(false);
        result.EnsureSuccessStatusCode();
        return result.StatusCode==System.Net.HttpStatusCode.NoContent ? default :
            await result.Content.ReadFromJsonAsync<JsonElement>().ConfigureAwait(false);
    }

    private async Task Release()
    {
        try { await Request("lock",new {}).ConfigureAwait(false); } catch { /* The server also expires the session. */ }
    }

    private void EndSession()
    {
        expiry.Stop();
        generation++;
        if(session!=null) _=Release();
        session=null;
        busy=false;
    }

    internal void Lock()
    {
        EndSession();
        Refresh.IsEnabled=SaveEditor.IsEnabled=EditorScroll.IsEnabled=tools.IsHitTestVisible=filter.IsEnabled=rows.IsHitTestVisible=true;
        rows.Children.Clear();
        displayedSection=-1;
        saveEditor=null;
        Refresh.Visibility=tools.Visibility=filter.Visibility=Visibility.Collapsed;
        Drawer.IsPaneOpen=false;
        Editor.Children.Clear();
        query="";
        AdminNav.IsPaneVisible=false;
        (App.MainWindowInstance as MainWindow)?.UpdateWorkspaceChrome();
        AdminNav.SelectedItem=null;
        Heading.Visibility=Visibility.Collapsed;
        panel.MaxWidth=440;
        panel.HorizontalAlignment=HorizontalAlignment.Stretch;
        scroll.VerticalContentAlignment=VerticalAlignment.Center;
        scroll.ChangeView(null,0,null,true);
        search.Text="";
        offset=0;
        status.Text="";
        status.Visibility=Visibility.Collapsed;
        if(!IsLoaded || App.GetService<IAuthService>().CurrentUser?.Role!="ADMIN")return;
        var form=new StackPanel { Spacing=16 };
        var surface=Card(form);
        surface.Padding=new Thickness(24);
        rows.Children.Add(surface);
        form.Children.Add(new FontIcon { Glyph="\uE72E",FontSize=26,Margin=new Thickness(0,4,0,0),
            Foreground=(Brush)Application.Current.Resources["AccentTextFillColorPrimaryBrush"] });
        var intro=new StackPanel {Spacing=4};
        intro.Children.Add(new TextBlock {Text="Unlock Admin Center",FontSize=22,TextAlignment=TextAlignment.Center,
            FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        var hint=Muted("Enter your password and a fresh code from your authenticator app.");
        hint.TextAlignment=TextAlignment.Center;
        intro.Children.Add(hint);
        form.Children.Add(intro);
        var password=new PasswordBox { Header="Admin password",MaxLength=128,PlaceholderText="Enter password" };
        var code=new PasswordBox { Header="Authenticator code", MaxLength=6,PlaceholderText="6-digit code" };
        form.Children.Add(password);
        form.Children.Add(code);
        void Unlock()
        {
            if(busy || session!=null)return;
            if(password.Password.Length==0 || code.Password.Length!=6 || !code.Password.All(char.IsAsciiDigit))
            {
                hint.Text="Enter your password and a six-digit code.";
                (password.Password.Length==0?password:code).Focus(FocusState.Keyboard);
                return;
            }
            status.Visibility=Visibility.Visible;
            Run(async version=>{
            var pending=Request("unlock",new {password=password.Password,code=code.Password});
            password.Password=code.Password="";
            var data=await pending;
            if(version!=generation)return;
            session=data.GetProperty("token").GetString();
            expiry.Start();

            panel.ClearValue(FrameworkElement.MaxWidthProperty);
            scroll.VerticalContentAlignment=VerticalAlignment.Top;
            Heading.Visibility=Visibility.Visible;
            panel.HorizontalAlignment=HorizontalAlignment.Stretch;
            Refresh.Visibility=Visibility.Visible;
            AdminNav.IsPaneVisible=true;
            (App.MainWindowInstance as MainWindow)?.UpdateWorkspaceChrome();
            AdminNav.IsPaneOpen=AdminNav.DisplayMode==NavigationViewDisplayMode.Expanded;
            offset=0;
            AdminNav.SelectedItem=AdminNav.MenuItems[0];
            await Render(version);
            });
        }
        var unlock=ActionButton("Unlock",Unlock);
        unlock.Style=(Style)Application.Current.Resources["AccentButtonStyle"];
        unlock.HorizontalAlignment=HorizontalAlignment.Stretch;
        unlock.MinHeight=36;
        form.Children.Add(unlock);
        password.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Enter){e.Handled=true;code.Focus(FocusState.Keyboard);}};
        code.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Enter){e.Handled=true;Unlock();}};
        DispatcherQueue.TryEnqueue(()=>{if(password.IsLoaded)password.Focus(FocusState.Programmatic);});
    }

    private async void Run(Func<int,Task> work)
    {
        if(busy || !IsLoaded)return;
        busy=true;
        var version=generation;
        Refresh.IsEnabled=SaveEditor.IsEnabled=EditorScroll.IsEnabled=tools.IsHitTestVisible=filter.IsEnabled=rows.IsHitTestVisible=false;
        if(session==null)status.Text="Working…";
        try { await work(version); }
        catch(Exception ex)
        {
            if(version!=generation)return;
            var code=(ex as HttpRequestException)?.StatusCode;
            if(code is System.Net.HttpStatusCode.Unauthorized or System.Net.HttpStatusCode.Forbidden)
            {
                Lock();
                status.Visibility=Visibility.Visible;
                status.Text="Check your password and enter a fresh authenticator code.";
                return;
            }
            Feedback(code switch {
                System.Net.HttpStatusCode.Conflict=>"This record is in use or already exists. Check the code and refresh.",
                System.Net.HttpStatusCode.NotFound=>"The record changed or a referenced code was not found. Refresh and try again.",
                System.Net.HttpStatusCode.BadRequest=>"Check all required fields and codes.",
                System.Net.HttpStatusCode.TooManyRequests=>"Too many attempts. Please wait before trying again.",
                _=>"Could not confirm the result. Refresh before retrying."
            });
        }
        finally { if(version==generation){busy=false;Refresh.IsEnabled=SaveEditor.IsEnabled=EditorScroll.IsEnabled=tools.IsHitTestVisible=filter.IsEnabled=rows.IsHitTestVisible=true;} }
    }

    private void LoadSection() => Run(Render);
    private void Change(string path,object body) => Run(async version=>{
        await Request(path,body);
        if(version!=generation)return;
        Drawer.IsPaneOpen=false;
        await Render(version);
        if(version==generation)status.Text="Changes saved.";
    });
    private readonly ComboBox filter = new() { ItemsSource = new[] { "All users", "Active", "Suspended", "Deleted" }, SelectedIndex=0 };
    private readonly Grid tools = new() {ColumnSpacing=8};
    private readonly Button add = new();
    private readonly Button find = new() {Content=new FontIcon { Glyph="\uE721",FontSize=16 }};
    private string query="";
    private int section;
    private static readonly string[] Routes = ["overview","clients","users","audit","country","currency","health","control","settings"];

    private void SetupTools()
    {
        filter.CornerRadius=(CornerRadius)Application.Current.Resources["WorkspaceActionRadius"];
        filter.Padding=new Thickness(14,5,10,6);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(filter,"Filter users by status");
        find.Style=(Style)Application.Current.Resources["SubtleButtonStyle"];
        find.HorizontalAlignment=HorizontalAlignment.Left;
        find.Margin=new Thickness(5,0,0,0);
        find.Width=find.Height=30;
        find.Padding=new Thickness(0);
        find.CornerRadius=new CornerRadius(15);
        add.Style=(Style)Application.Current.Resources["SmallHeaderAccentButtonStyle"];
        search.Style=(Style)Application.Current.Resources["WorkspaceSearchField"];
        PillSearch.Apply(search);
        search.Padding=new Thickness(40,5,10,6);
        Drawer.SizeChanged+=(_,e)=>Drawer.OpenPaneLength=Math.Min(480,e.NewSize.Width);
        CloseEditor.Click+=(_,_)=>Drawer.IsPaneOpen=false;
        Drawer.PaneClosed+=(_,_)=>{if(!Drawer.IsPaneOpen){Editor.Children.Clear(); saveEditor=null;}};
        Refresh.Click+=(_,_)=>LoadSection();
        tools.ColumnDefinitions.Add(new ColumnDefinition());
        tools.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
        tools.Children.Add(search);
        Grid.SetColumn(add,1);
        tools.Children.Add(find);
        tools.Children.Add(add);
        ToolTipService.SetToolTip(find,"Search");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(find,"Search");
        find.Click+=(_,_)=>Search();
        search.KeyDown+=(_,e)=>{if(e.Key==Windows.System.VirtualKey.Enter)Search();};
        add.Click+=(_,_)=>EditReference(null);
        filter.SelectionChanged+=(_,_)=>{if(!busy && session!=null && section==2)Search();};
        panel.Children.Add(bodyPanel);
        bodyPanel.Children.Add(status);
        bodyPanel.Children.Add(tools);
        bodyPanel.Children.Add(filter);
        bodyPanel.Children.Add(rows);
    }

    private void Search()
    {
        if(busy || session==null)return;
        query=search.Text.Trim();
        offset=0;
        LoadSection();
    }

    private void OpenEditor(string title,UIElement body,string primary,Action save)
    {
        EditorTitle.Text=title;
        EditorMessage.IsOpen=false;
        SaveEditor.Content=primary;
        saveEditor=save;
        Editor.Children.Clear();
        Editor.Children.Add(body);
        EditorScroll.ChangeView(null,0,null,true);
        Drawer.IsPaneOpen=true;
    }

    private void Feedback(string message)
    {
        if(Drawer.IsPaneOpen)
        {
            EditorMessage.Message=message;
            EditorMessage.IsOpen=true;
            EditorScroll.ChangeView(null,0,null,true);
        }
        else status.Text=message;
    }

    private void Confirm(string title,string detail,string path,object body)
    {
        var box=new StackPanel {Spacing=12};
        box.Children.Add(Label(detail));
        OpenEditor(title,box,title,()=>Change(path,body));
    }

    private static Border Card(UIElement body) => new()
    {
        Style=(Style)Application.Current.Resources["FluentCardStyle"],Child=body,Padding=new Thickness(16,12,16,12)
    };

    private static TextBlock Muted(string text) => new()
    {
        Text=text, TextWrapping=TextWrapping.Wrap, Opacity=0.74, FontSize=13
    };

    private static Border Item(string title,string caption,string? action=null,Action? click=null)
    {
        var content=new Grid {ColumnSpacing=12};
        content.ColumnDefinitions.Add(new ColumnDefinition());
        content.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
        var info=new StackPanel {Spacing=3,VerticalAlignment=VerticalAlignment.Center};
        info.Children.Add(new TextBlock {Text=title,FontWeight=Microsoft.UI.Text.FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
        info.Children.Add(Muted(caption));
        content.Children.Add(info);
        if(action!=null && click!=null)
        {
            var button=ActionButton(action,click);
            Grid.SetColumn(button,1);
            content.Children.Add(button);
        }
        return Card(content);
    }

    private void Metrics(JsonElement data,params (string key,string label)[] fields)
    {
        var metrics=new MetricPanel();
        foreach(var (key,label) in fields)
        {
            var (glyph,brush)=key switch
            {
                "users"=>("\uE716","PortfolioBrush"),
                "connections"=>("\uE71B","FlowIncomeBrush"),
                "journals"=>("\uE8A5","FlowSavingsBrush"),
                _=>("\uE7BA","FlowExpenseBrush")
            };
            metrics.Children.Add(new KpiCardControl
            {
                Title=label,Value=data.GetProperty(key).GetInt32().ToString("N0"),
                Glyph=glyph,IconBrush=FinanceChart.Ink(brush)
            });
        }
        rows.Children.Add(metrics);
    }

    private void Go(int index) => AdminNav.SelectedItem=AdminNav.MenuItems.OfType<NavigationViewItem>().ElementAt(index);
    private static string Text(JsonElement item,string key)=>item.GetProperty(key).GetString()??"";
    private void AuditTable(JsonElement entries)
    {
        if (entries.GetArrayLength()==0) return;
        var grid=new Grid {ColumnSpacing=14};
        grid.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(1,GridUnitType.Star),MaxWidth=182});
        grid.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(1,GridUnitType.Star),MaxWidth=164});
        grid.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(1.6,GridUnitType.Star)});

        void AddRow(string time,string action,string target)
        {
            var index=grid.RowDefinitions.Count;
            grid.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
            if(index>0)
            {
                var divider=new Border {Height=1,Background=Heading.Foreground,Opacity=0.12,VerticalAlignment=VerticalAlignment.Top};
                Grid.SetColumnSpan(divider,3);
                Grid.SetRow(divider,index);
                grid.Children.Add(divider);
            }
            var cells=new[]{time,action,target};
            for(int col=0;col<cells.Length;col++)
            {
                var cell=Label(cells[col]);
                cell.Margin=new Thickness(0,11,0,11);
                cell.VerticalAlignment=VerticalAlignment.Center;
                if(index==0 || col==1)cell.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
                if(index>0 && col==0)cell.Opacity=0.75;
                if(index>0 && col==2)cell.IsTextSelectionEnabled=true;
                Grid.SetColumn(cell,col);
                Grid.SetRow(cell,index);
                grid.Children.Add(cell);
            }
        }

        AddRow("Local time","Action","Target");
        foreach(var entry in entries.EnumerateArray())
        {
            var date=entry.GetProperty("created").GetDateTimeOffset().LocalDateTime;
            var action=Text(entry,"action");
            var target=action is "CREATE_ADMIN" or "UNLOCK" ? "Admin Center" : Text(entry,"target");
            AddRow(date.ToString("g"),action.Replace('_',' '),target);
        }
        var surface=Card(grid);
        surface.Padding=new Thickness(16,0,16,0);
        rows.Children.Add(surface);
    }

    private void Overview(JsonElement data)
    {
        Metrics(data,("users","Users"),("connections","Active connections"),("journals","Posted journals"),("blocked","Blocked callbacks"));
        var chart=new AdminActivity();
        chart.Update(data.GetProperty("trend"));
        rows.Children.Add(chart);
        rows.Children.Add(Item("User access",$"{data.GetProperty("suspended")} suspended accounts","Manage users",()=>Go(2)));
        rows.Children.Add(Item("RichScript Connect",data.GetProperty("paused").GetBoolean()?"Writes paused":"Writes enabled","Manage clients",()=>Go(1)));
        rows.Children.Add(new TextBlock {Text="Recent activity",FontSize=18,Margin=new Thickness(0,8,0,0)});
        AuditTable(data.GetProperty("recent"));
        rows.Children.Add(ActionButton("View audit history",()=>Go(3)));
    }

    private void EditUser(JsonElement entry)
    {
        var id=Text(entry,"id");
        var email=Text(entry,"email");
        var active=entry.GetProperty("isActive").GetBoolean();
        var box=new StackPanel {Spacing=12};
        box.Children.Add(Label(email));
        box.Children.Add(Muted(entry.GetProperty("lastLoginAt").ValueKind==JsonValueKind.Null?"No sign-ins recorded":
            $"Last sign-in   {entry.GetProperty("lastLoginAt").GetDateTimeOffset().LocalDateTime:g}"));
        var first=new TextBox {Header="First name",Text=Text(entry,"firstName"),MaxLength=80};
        var last=new TextBox {Header="Last name",Text=Text(entry,"lastName"),MaxLength=80};
        box.Children.Add(first);
        box.Children.Add(last);
        box.Children.Add(new TextBlock {Text="Account access",FontSize=18,Margin=new Thickness(0,10,0,0)});
        var toggle=active?"Suspend account":"Restore access";
        box.Children.Add(ActionButton(toggle,()=>Confirm(toggle,email+(active?" will lose access. Existing sessions and connections will be revoked.":" will be able to sign in again."),"users",new{id,active=!active})));
        box.Children.Add(ActionButton("Revoke sessions",()=>Confirm("Revoke sessions","Sign out "+email+" on every device, disconnect agents and cancel pending requests.","users",new{id,action="REVOKE"})));
        box.Children.Add(ActionButton("Delete user",()=>Confirm("Delete user","Move "+email+" to Deleted and revoke access. Financial records are retained. You can recover the account later.","users",new{id,action="DELETE"})));
        OpenEditor("Manage user",box,"Save changes",()=>Change("users",new{id,action="EDIT",firstName=first.Text.Trim(),lastName=last.Text.Trim()}));
    }

    private static FrameworkElement StatusIndicator(string state)
    {
        var tone=state switch
        {
            "Active" or "VERIFIED"=>"Success",
            "Suspended"=>"Caution",
            "BLOCKED"=>"Critical",
            _=>"Neutral"
        };
        var text=Label(state switch {
            "VERIFIED"=>"Verified", "UNVERIFIED"=>"Unverified", "BLOCKED"=>"Blocked", _=>state
        });
        if (state is "Active" or "Suspended" or "Deleted")
        {
            var indicator=new Grid {ColumnSpacing=8,HorizontalAlignment=HorizontalAlignment.Left};
            indicator.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
            indicator.ColumnDefinitions.Add(new ColumnDefinition());
            var dot=new Microsoft.UI.Xaml.Shapes.Ellipse {Width=7,Height=7,VerticalAlignment=VerticalAlignment.Center};
            void UpdateDot() => dot.Fill=(Brush)Application.Current.Resources[$"SystemFillColor{tone}Brush"];
            UpdateDot();
            dot.ActualThemeChanged+=(_,_)=>UpdateDot();
            text.FontSize=13;
            text.VerticalAlignment=VerticalAlignment.Center;
            Grid.SetColumn(text,1);
            indicator.Children.Add(dot);
            indicator.Children.Add(text);
            return indicator;
        }
        text.FontSize=12;
        text.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        text.VerticalAlignment=VerticalAlignment.Center;
        var badge=new Border {
            HorizontalAlignment=HorizontalAlignment.Left,
            VerticalAlignment=VerticalAlignment.Center,
            MinHeight=24, Padding=new Thickness(10,3,10,3), CornerRadius=new CornerRadius(12),
            Child=text
        };
        void UpdateColors()
        {
            var resources=Application.Current.Resources;
            badge.Background=(Brush)resources[$"SystemFillColor{tone}BackgroundBrush"];
            text.Foreground=(Brush)resources[tone=="Neutral"?"TextFillColorPrimaryBrush":$"SystemFillColor{tone}Brush"];
        }
        UpdateColors();
        badge.ActualThemeChanged+=(_,_)=>UpdateColors();
        return badge;
    }

    private static Grid TableRow(string name,string detail,string state,string action,Action? execute=null,string? symbol=null,bool statusBadge=false)
    {
        var row=new Grid {ColumnSpacing=12,Padding=new Thickness(4,10,4,10)};
        row.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        row.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        int start=symbol==null?0:1;
        if(symbol!=null)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(62)});
            var mark=Label(symbol);
            mark.HorizontalAlignment=HorizontalAlignment.Center;
            mark.VerticalAlignment=VerticalAlignment.Center;
            mark.TextAlignment=TextAlignment.Center;
            mark.FontSize=execute==null?13:18;
            Grid.SetRowSpan(mark,2);
            mark.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
            row.Children.Add(mark);
        }
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(112)});
        row.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(symbol==null?110:70)});
        var identity=new StackPanel {Spacing=2,VerticalAlignment=VerticalAlignment.Center};
        var title=Label(name);
        title.FontWeight=Microsoft.UI.Text.FontWeights.SemiBold;
        identity.Children.Add(title);
        if(detail.Length>0)identity.Children.Add(Muted(detail));
        var value=statusBadge?StatusIndicator(state):Muted(state);
        value.VerticalAlignment=VerticalAlignment.Center;
        FrameworkElement control=execute==null?Muted(action):ActionButton(action,execute);
        control.HorizontalAlignment=HorizontalAlignment.Right;
        control.VerticalAlignment=VerticalAlignment.Center;
        Grid.SetColumn(identity,start);
        Grid.SetColumn(value,start+1);
        Grid.SetColumn(control,start+2);
        Grid.SetRowSpan(control,2);
        row.Children.Add(identity);
        row.Children.Add(value);
        row.Children.Add(control);
        row.SizeChanged+=(_,args)=>{
            var compact=args.NewSize.Width<460;
            if(execute==null) value.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            else
            {
                Grid.SetColumn(value,compact?start:start+1);
                Grid.SetRow(value,compact?1:0);
                value.Margin=new Thickness(0,compact?4:0,0,0);
            }
            row.ColumnDefinitions[start+1].Width=new GridLength(compact?0:112);
        };
        return row;
    }

    private void EditReference(JsonElement? record)
    {
        var country=section==4;
        var route=Routes[section];
        var creating=!record.HasValue;
        string Field(string name)=>record is { } value?Text(value,name):"";
        var previous=Field(country?"name":"label");
        var box=new StackPanel {Spacing=12};
        var code=new TextBox {Header=country?"Country code (2 letters)":"Currency code (3 letters)",Text=Field("code"),MaxLength=country?2:3,IsReadOnly=!creating};
        var name=new TextBox {Header="Display name",Text=previous,MaxLength=100};
        var detail=new TextBox {Header=country?"Default currency code":"Currency symbol",MaxLength=country?3:16,Text=Field(country?"defaultCurrencyCode":"symbol"),IsReadOnly=!creating};
        var digits=new ComboBox {Header="Decimal places",ItemsSource=new[]{0,1,2,3,4},SelectedIndex=record is {} v && !country?v.GetProperty("decimals").GetInt32():2,IsEnabled=creating};
        box.Children.Add(code);
        box.Children.Add(name);
        box.Children.Add(detail);
        if(!country)box.Children.Add(digits);
        void Save(){
            var key=code.Text.Trim().ToUpperInvariant();
            var label=name.Text.Trim();
            if(!creating)Change(route,new{code=key,label,previous});
            else if(country)Change(route,new{action="CREATE",code=key,label,defaultCurrencyCode=detail.Text.Trim().ToUpperInvariant()});
            else Change(route,new{action="CREATE",code=key,label,symbol=detail.Text.Trim(),decimals=digits.SelectedIndex});
        }
        if(!creating && code.Text is not ("IN" or "INR"))
            box.Children.Add(ActionButton("Delete "+route,()=>Confirm("Delete "+route,$"Remove {previous} ({code.Text}) from the catalog? Only unused records can be deleted.",route,new{action="DELETE",code=code.Text,previous})));
        OpenEditor((creating?"Add ":"Edit ")+route,box,creating?"Add "+route:"Save changes",Save);
    }
    private void ShowPreferences()
    {
        status.Text="Appearance and admin security";
        var service=App.GetService<ISettingsService>();
        string[] themes=["Default","Light","Dark"];
        var picker=new ComboBox { ItemsSource=new[]{"Use system setting","Light","Dark"},
            SelectedIndex=Math.Max(0,Array.IndexOf(themes,service.Settings.AppTheme)) };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(picker,"App theme");
        picker.SelectionChanged+=(_,_)=>{
            if(picker.SelectedIndex<0)return;
            service.Settings.AppTheme=themes[picker.SelectedIndex];
            service.SaveSettings();
        };
        var appearance=new WrapRow();
        var info=new StackPanel {Spacing=3,VerticalAlignment=VerticalAlignment.Center};
        info.Children.Add(new TextBlock {Text="Appearance",FontWeight=Microsoft.UI.Text.FontWeights.SemiBold});
        info.Children.Add(Muted("Applies to RichScript on this device."));
        appearance.Children.Add(info);
        appearance.Children.Add(picker);
        rows.Children.Add(Card(appearance));
        rows.Children.Add(Item("Admin password","Changing your password signs you out on all devices.","Change password",EditPassword));
    }

    private void EditPassword()
    {
        var box=new StackPanel {Spacing=12};
        var current=new PasswordBox {Header="Current password",MaxLength=128};
        var next=new PasswordBox {Header="New password",MaxLength=72};
        var repeat=new PasswordBox {Header="Confirm new password",MaxLength=72};
        var code=new TextBox {Header="Authenticator code",MaxLength=6,PlaceholderText="6 digits"};
        box.Children.Add(current);
        box.Children.Add(next);
        box.Children.Add(Muted("Use at least 14 characters and no more than 72 UTF-8 bytes."));
        box.Children.Add(repeat);
        box.Children.Add(code);
        box.Children.Add(Muted("Use a new code from your authenticator. After saving, sign in again on each device."));
        OpenEditor("Change admin password",box,"Save and sign out",()=>{
            if(current.Password.Length==0){Feedback("Enter your current password.");return;}
            if(next.Password.Length<14 || System.Text.Encoding.UTF8.GetByteCount(next.Password)>72)
                {Feedback("Use at least 14 characters and at most 72 UTF-8 bytes.");return;}
            if(next.Password==current.Password){Feedback("Choose a different password.");return;}
            if(next.Password!=repeat.Password){Feedback("The new passwords don’t match.");return;}
            if(code.Text.Length!=6 || !code.Text.All(char.IsAsciiDigit)){Feedback("Enter the six-digit authenticator code.");return;}
            Run(async version=>{
                try
                {
                    await Request("password",new {currentPassword=current.Password,newPassword=next.Password,code=code.Text});
                }
                catch(HttpRequestException ex) when(ex.StatusCode==System.Net.HttpStatusCode.BadRequest)
                {
                    code.Text="";
                    if(version==generation)Feedback("Check your current password and use a fresh authenticator code.");
                    return;
                }
                if(version!=generation)return;
                current.Password=next.Password=repeat.Password=code.Text="";
                session=null;
                SignOut();
            });
        });
    }

    private async Task Render(int version)
    {
        var selected=(NavigationViewItem)AdminNav.SelectedItem;
        if(AdminNav.DisplayMode!=NavigationViewDisplayMode.Expanded)AdminNav.IsPaneOpen=false;
        section=AdminNav.MenuItems.OfType<NavigationViewItem>().ToList().IndexOf(selected);
        var route=Routes[section];
        Heading.Text=selected.Content.ToString();
        filter.Visibility=section==2?Visibility.Visible:Visibility.Collapsed;
        tools.Visibility=section is >=1 and <=5?Visibility.Visible:Visibility.Collapsed;
        add.Visibility=section is 4 or 5?Visibility.Visible:Visibility.Collapsed;
        add.Content="Add "+route;
        search.PlaceholderText=section switch {1=>"Search callbacks",2=>"Search name or email",3=>"Search action or target",5=>"Search name, symbol or code",_=>"Search name or code"};
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search,search.PlaceholderText);
        var kind=new[]{"all","active","suspended","deleted"}[Math.Max(0,filter.SelectedIndex)];
        Refresh.Visibility=route=="settings"?Visibility.Collapsed:Visibility.Visible;
        var data=route=="settings"?default:await Request($"{route}?offset={offset}&search={Uri.EscapeDataString(query)}&filter={kind}");
        if(version!=generation)return;
        rows.Children.Clear();
        scroll.ChangeView(null,0,null,true);
        if(displayedSection!=section)
        {
            displayedSection=section;
            entrance.Play(bodyPanel);
        }
        if(route=="settings"){ShowPreferences();return;}
        status.Text=section switch {
            0=>"Workspace activity and access",
            1=>"Review callback ownership and manage agent permissions.",
            2=>"Manage profiles, sign-ins and connected agents.",
            3=>"Read-only history of administrative actions.",
            4=>"Manage the country list and view default currencies.",
            5=>"Manage currencies. Codes and precision stay fixed after creation.",
            6=>"Read-only checks across all journals, grouped by currency.",
            _=>"Manage posting for all connected agents."
        };
        if(section==0){Overview(data);return;}
        if(section==7)
        {
            var paused=data.GetProperty("paused").GetBoolean();
            var action=paused?"Resume writes":"Pause writes";
            rows.Children.Add(Item(paused?"Writes paused":"Writes enabled","Read access stays available.",action,()=>
                Confirm(action,"This affects every agent, including pending approvals.",route,new{paused=!paused})));
            return;
        }
        if(section==6)
        {
            Metrics(data,("journals","Journals checked"),("incomplete","Incorrect line count"),("unbalanced","Unbalanced journals"));
            rows.Children.Add(ActionButton("Run checks again",LoadSection));
            return;
        }
        var list=section==1?data.GetProperty("clients"):data;
        var table=new StackPanel();
        if(section!=3 && list.GetArrayLength()>0)
        {
            table.Children.Add(TableRow(section switch {1=>"Callback",2=>"User",4=>"Country",_=>"Currency"},
                "",section is 1 or 2?"Status":"Code","Actions",symbol:section==5?"Symbol":null));
            var surface=Card(table);
            surface.Padding=new Thickness(12,2,12,4);
            rows.Children.Add(surface);
        }
        if(section==3) AuditTable(list);
        else foreach(var entry in list.EnumerateArray())
        {
            table.Children.Add(new Border {Height=1,Background=Heading.Foreground,Opacity=0.1});
            if(section==1)
            {
                table.Children.Add(TableRow(Text(entry,"callback"),"",Text(entry,"status"),"Permissions",()=>
                    ClientEditor(entry,data.GetProperty("permissions")),statusBadge:true));
            }
            else if(section==2)
            {
                var email=Text(entry,"email");
                var deleted=entry.GetProperty("deletedAt").ValueKind!=JsonValueKind.Null;
                var state=deleted?"Deleted":entry.GetProperty("isActive").GetBoolean()?"Active":"Suspended";
                table.Children.Add(TableRow((Text(entry,"firstName")+" "+Text(entry,"lastName")).Trim(),email,state,
                    deleted?"Recover":"Manage",()=>{
                        if(deleted)Confirm("Recover user",email+" will return to Suspended. Restore access separately.",route,new{id=Text(entry,"id"),action="RECOVER"});
                        else EditUser(entry);
                    },statusBadge:true));
            }
            else if(section is 4 or 5)
            {
                var detail=section==4?"Default currency  "+Text(entry,"defaultCurrencyCode"):
                    entry.GetProperty("decimals")+" decimal places";
                table.Children.Add(TableRow(Text(entry,section==4?"name":"label"),detail,Text(entry,"code"),"Edit",
                    ()=>EditReference(entry),section==5?Text(entry,"symbol"):null));
            }
        }
        if(list.GetArrayLength()==0)rows.Children.Add(Label("No records found."));
        var pages=new StackPanel {Orientation=Orientation.Horizontal,Spacing=10};
        if(offset>0)pages.Children.Add(ActionButton("Previous",()=>{offset-=20;LoadSection();}));
        if(list.GetArrayLength()==20)pages.Children.Add(ActionButton("Next",()=>{offset+=20;LoadSection();}));
        if(pages.Children.Count>0)rows.Children.Add(pages);
    }
    private void ClientEditor(JsonElement client,JsonElement permissions)
    {
        var box=new StackPanel {Spacing=8};
        var callback=client.GetProperty("callback").GetString();
        box.Children.Add(Label(callback!));
        box.Children.Add(Label("Verify publisher ownership of this exact callback independently. Saving disconnects existing grants. Users must reconnect and approve every change."));
        var evidence=new TextBox {Header="Review evidence or reason (12+ characters)",MaxLength=500,Text=client.GetProperty("evidence").GetString()};
        box.Children.Add(evidence);
        var checks=new List<CheckBox>();
        foreach(var permission in permissions.EnumerateObject())
        {
            var check=new CheckBox {Tag=permission.Name,Content=Label(permission.Value.GetString()!),
                IsChecked=client.GetProperty("scopes").EnumerateArray().Any(v=>v.GetString()==permission.Name)};
            box.Children.Add(check);
            checks.Add(check);
        }
        void Save(string state)
        {
            var scopes=checks.Where(c=>c.IsChecked==true).Select(c=>(string)c.Tag).ToArray();
            if((evidence.Text??"").Trim().Length<12 || (state=="VERIFIED" && !scopes.Any(s=>s.EndsWith(":read"))))
            {Feedback("Provide review evidence and select a read permission for verification.");return;}
            Change("clients",new{callback,status=state,evidence=evidence.Text,scopes});
        }

        box.Children.Add(ActionButton("Remove verification",()=>Save("UNVERIFIED")));
        box.Children.Add(ActionButton("Block callback",()=>Save("BLOCKED")));
        OpenEditor("Manage client",box,"Verify and save",()=>Save("VERIFIED"));
    }
}
