using Community.VisualStudio.Toolkit;
using IQueryableObjectSource;
using Microsoft.VisualStudio.Extensibility.DebuggerVisualizers;
using Microsoft.VisualStudio.PlatformUI;
using Microsoft.Web.WebView2.Core;
using Nerdbank.Streams;
using System.Buffers;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Color = System.Drawing.Color;
using MessageBox = System.Windows.MessageBox;

namespace EFCore.Visualizer;

public partial class QueryPlanUserControl : UserControl
{
    private const int MaxExpressionLength = 80;

    private string? filePath;
    private readonly VisualizerTarget visualizerTarget;
    private static readonly string AssemblyLocation = Path.GetDirectoryName(typeof(QueryPlanUserControl).Assembly.Location);

    private Color backgroundColor = VSColorTheme.GetThemedColor(ThemedDialogColors.WindowPanelBrushKey);
    private readonly RatingPrompt ratingPrompt = new RatingPrompt("GiorgiDalakishvili.EFCoreVisualizer", "EFCore Visualizer", General.Instance, requestsBeforePrompt: 1);

    public QueryPlanUserControl(VisualizerTarget visualizerTarget)
    {
        this.visualizerTarget = visualizerTarget;
        InitializeComponent();

        Loaded += QueryPlanUserControlLoaded;
        Unloaded += QueryPlanUserControlUnloaded;
    }

    private void QueryPlanUserControlLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= QueryPlanUserControlLoaded;

        try
        {
            ShowExpression(GetExpression());
        }
        catch (Exception ex)
        {
            // The plan matters more than the name, so a Visual Studio without this preview API still shows the plan.
            Debug.WriteLine(ex);
        }
    }

    // A separate method, so that the caller can catch the MissingMethodException if Visual Studio removes the property.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private string? GetExpression()
    {
#pragma warning disable VSEXTPREVIEW_DEBUGGERVISUALIZERS_EXPRESSION // A preview API: it may change or go away.
        return visualizerTarget.OriginalVisualizedExpression;
#pragma warning restore VSEXTPREVIEW_DEBUGGERVISUALIZERS_EXPRESSION
    }

    /// <summary>
    /// Shows which variable the plan belongs to, in the window's title. Visual Studio has no API for that. Its dialog
    /// draws the title itself, in a TextBlock with the same text as Window.Title, so both have to change. If that
    /// TextBlock isn't there, the expression goes above the plan.
    /// </summary>
    private void ShowExpression(string? expression)
    {
        // An expression from the Watch window can be long, and one from the editor can span lines.
        expression = string.Join(" ", (expression ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        if (expression.Length == 0)
        {
            return;
        }

        if (expression.Length > MaxExpressionLength)
        {
            expression = expression.Substring(0, MaxExpressionLength) + "\u2026";
        }

        var window = Window.GetWindow(this);
        if (window != null && !string.IsNullOrEmpty(window.Title) && FindTextBlock(window, window.Title) is { } titleText)
        {
            var title = $"{window.Title} - {expression}";
            titleText.Text = title;
            window.Title = title;
        }
        else
        {
            expressionText.Text = expression;
            expressionText.Visibility = Visibility.Visible;
        }
    }

    private TextBlock? FindTextBlock(DependencyObject parent, string text)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child == this)
            {
                continue;
            }

            if (child is TextBlock textBlock && textBlock.Text == text)
            {
                return textBlock;
            }

            if (FindTextBlock(child, text) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private void QueryPlanUserControlUnloaded(object sender, RoutedEventArgs e)
    {
        SafeDeleteFile(filePath);

        Unloaded -= QueryPlanUserControlUnloaded;
    }

#pragma warning disable VSTHRD100 // Avoid async void methods
    protected override async void OnInitialized(EventArgs e)
#pragma warning restore VSTHRD100 // Avoid async void methods
    {
        try
        {
            base.OnInitialized(e);

            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: Path.Combine(AssemblyLocation, "WVData"));
            await webView.EnsureCoreWebView2Async(environment);

            webView.CoreWebView2.Profile.PreferredColorScheme = IsBackgroundDarkColor(backgroundColor) ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
#if !DEBUG
            webView.CoreWebView2.Settings.AreBrowserAcceleratorKeysEnabled = false;
            webView.CoreWebView2.Settings.AreDefaultContextMenusEnabled = false;
#endif
            (_, _, filePath) = await GetQueryAsync();

            var (isError, error, planFilePath) = await GetQueryPlanAsync();

            if (isError && !string.IsNullOrWhiteSpace(error))
            {
                MessageBox.Show(error, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            else
            {
                SafeDeleteFile(filePath);
                filePath = planFilePath;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Cannot retrieve query plan: " + ex.Message, "Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            if (!string.IsNullOrEmpty(filePath))
            {
                webView.CoreWebView2.Navigate(filePath);

                ratingPrompt.RegisterSuccessfulUsage();
            }
        }
    }

    private async Task<(bool isError, string error, string data)> GetQueryAsync()
    {
        var message = new ReadOnlySequence<byte>([(byte)OperationType.GetQuery]);
        var response = await visualizerTarget.ObjectSource.RequestDataAsync(message, CancellationToken.None);

        return ReadString(response);
    }

    private async Task<(bool isError, string error, string data)> GetQueryPlanAsync()
    {
        var message = new ReadOnlySequence<byte>([(byte)OperationType.GetQueryPlan]);
        var response = await visualizerTarget.ObjectSource.RequestDataAsync(message, CancellationToken.None);

        return ReadString(response);
    }

    private static (bool isError, string error, string data) ReadString(ReadOnlySequence<byte>? response)
    {
        if (response.HasValue)
        {
            using var stream = response.Value.AsStream();
            // UTF-8, as the object source writes it (StreamExtensions). Encoding.Default is the ANSI code page here.
            using var binaryReader = new BinaryReader(stream, Encoding.UTF8);
            var isError = binaryReader.ReadBoolean();

            var data = binaryReader.ReadString();
            return isError ? (isError, data, "") : (isError, "", data);
        }

        return (true, string.Empty, string.Empty);
    }

    private void ButtonReviewClick(object sender, RoutedEventArgs e)
    {
        StartProcess("https://marketplace.visualstudio.com/items?itemName=GiorgiDalakishvili.EFCoreVisualizer&ssr=false#review-details");
    }

    private void ButtonSponsorClick(object sender, RoutedEventArgs e)
    {
        StartProcess("https://github.com/sponsors/Giorgi/");
    }

    private void ButtonGitHubClick(object sender, RoutedEventArgs e)
    {
        StartProcess("https://github.com/Giorgi/EFCore.Visualizer");
    }

    private void ButtonCoffeeClick(object sender, RoutedEventArgs e)
    {
        StartProcess("https://ko-fi.com/giorgi");
    }

    private static void StartProcess(string url)
    {
        try
        {
            Process.Start(url);
        }
        catch
        {
            // Ignore
        }
    }

    private static void SafeDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;

        try
        {
            File.Delete(path);
        }
        catch
        {
            // Ignore
        }
    }

    private static bool IsBackgroundDarkColor(Color color) => color.R * 0.2126 + color.G * 0.7152 + color.B * 0.0722 < 255 / 2.0;

    private void WebViewNavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _ = webView.CoreWebView2.ExecuteScriptAsync($"document.querySelector(':root').style.setProperty('--bg-color', 'RGB({backgroundColor.R}, {backgroundColor.G}, {backgroundColor.B})');");
    }
}