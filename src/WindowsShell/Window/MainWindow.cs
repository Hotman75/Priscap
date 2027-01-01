using System.ComponentModel;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using PrinterApp.App;
using PrinterApp.App.Hosting;
using PrinterApp.Storage.Files;
using PrinterApp.WindowsShell.Web;

namespace PrinterApp.WindowsShell.Window;

/// <summary>The only window: it holds the interface and nothing else.</summary>
internal sealed class MainWindow : Form
{
    private static readonly Size SmallestContent = new(960, 640);
    private static readonly Size FirstContent = new(1280, 800);

    private readonly AppHost _host;
    private readonly DataFolder _folder;
    private readonly WebView2 _view;
    private readonly TitleBar _title;

    public MainWindow(AppHost host, DataFolder folder)
    {
        _host = host;
        _folder = folder;
        // Every surface gets the final color: any of them can be visible before the first render.
        var background = WindowColors.Shell;
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = ProductInfo.Current.Name;
        Icon = new Icon(Resources.Open("app.ico")!);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = background;
        ClientSize = FirstContent;
        _view = new WebView2 { Dock = DockStyle.Fill, BackColor = background, DefaultBackgroundColor = background };
        Controls.Add(_view);
        _title = new TitleBar(this, new CaptionButtons(key => ShellText.Get(key, _host.Settings.Current.Language)));
        _view.ZoomFactorChanged += (_, _) => _title.Follow(_view.ZoomFactor);
    }

    /// <summary>The view of the interface, for what is laid over it.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public WebView2 Interface => _view;

    /// <summary>Can be called from any thread.</summary>
    public void CloseSoon() => this.Post(Close);

    /// <summary>Can be called from any thread.</summary>
    public void ComeForward() => this.Post(() =>
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    });

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _title.Remove();
        _title.Arrange();
    }

    protected override void WndProc(ref Message m)
    {
        // The first messages arrive while the window is still being built.
        if (_title is null || !_title.Handle(ref m, base.WndProc)) base.WndProc(ref m);
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        MinimumSize = SizeFromClientSize(LogicalToDeviceUnits(SmallestContent));
        FitScreen();
        try
        {
            await WebHost.StartAsync(_view, _host, _folder.PathOf("webview"), () => Stop("shell.stopped"));
        }
        catch (Exception ex)
        {
            _host.Journal.Failure(ex);
            // Closed while it was starting: nobody is left to tell.
            if (IsDisposed) return;
            Stop(ex is WebView2RuntimeNotFoundException ? "shell.webViewMissing" : "shell.startFailed");
        }
    }

    private void Stop(string reason)
    {
        MessageBox.Show(this, ShellText.Get(reason, _host.Settings.Current.Language), Text,
            MessageBoxButtons.OK, MessageBoxIcon.Error);
        Close();
    }

    /// <summary>On a small screen the window must not be larger than the space left by the task bar.</summary>
    private void FitScreen()
    {
        var area = Screen.FromControl(this).WorkingArea;
        if (Width <= area.Width && Height <= area.Height) return;
        MinimumSize = new Size(Math.Min(MinimumSize.Width, area.Width), Math.Min(MinimumSize.Height, area.Height));
        Bounds = Rectangle.Intersect(area, new Rectangle(area.Location, Size));
    }
}
