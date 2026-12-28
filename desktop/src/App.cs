using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using MediaColor = System.Windows.Media.Color;
using MediaColorConverter = System.Windows.Media.ColorConverter;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace PasswordVault
{
    public static class ScreenGuard
    {
        private const uint WDA_MONITOR = 0x00000001;
        private const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_19 = 19;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_20 = 20;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool SetProcessWorkingSetSize(IntPtr proc, IntPtr min, IntPtr max);

        [DllImport("kernel32.dll")]
        private static extern bool IsDebuggerPresent();

        private static readonly string[] BlockedInspectTools = new[]
        {
            "dnspy", "ilspy", "x64dbg", "x32dbg", "ollydbg", "ida", "ida64",
            "processhacker", "cheatengine", "fiddler", "wireshark", "dotpeek"
        };

        public static bool IsInspectionDetected()
        {
            try
            {
                if (System.Diagnostics.Debugger.IsAttached || IsDebuggerPresent()) return true;
                var procs = System.Diagnostics.Process.GetProcesses();
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        string name = (procs[i].ProcessName ?? "").ToLowerInvariant();
                        for (int j = 0; j < BlockedInspectTools.Length; j++)
                        {
                            if (name.Contains(BlockedInspectTools[j])) return true;
                        }
                    }
                    catch { }
                    finally { try { procs[i].Dispose(); } catch { } }
                }
            }
            catch { }
            return false;
        }

        public static string ProtectWindow(Window window)
        {
            var helper = new WindowInteropHelper(window);
            IntPtr hwnd = helper.Handle;
            if (hwnd == IntPtr.Zero) return "Chưa kích hoạt";

            ApplyDarkDwmFrame(hwnd, Theme.IsDarkMode);

            if (SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE))
            {
                return "Chặn chia sẻ màn hình: BẬT (Ẩn hoàn toàn)";
            }
            if (SetWindowDisplayAffinity(hwnd, WDA_MONITOR))
            {
                return "Chặn chia sẻ màn hình: BẬT (Màn hình đen)";
            }
            return "Chặn chia sẻ màn hình: Không hỗ trợ";
        }

        public static void ApplyDarkDwmFrame(IntPtr hwnd, bool dark)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int val = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_20, ref val, sizeof(int));
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_19, ref val, sizeof(int));
            }
            catch { }
        }

        public static void TrimMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, false);
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }
    }

    public static class AppIconHelper
    {
        private static ImageSource _cachedIcon;

        public static ImageSource GetAppIcon()
        {
            if (_cachedIcon != null) return _cachedIcon;

            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        _cachedIcon = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        _cachedIcon.Freeze();
                        return _cachedIcon;
                    }
                }
            }
            catch { }
            return null;
        }
    }

    public static class Theme
    {
        public static bool IsDarkMode = true;

        public static SolidColorBrush BgMain { get { return IsDarkMode ? Brush("#090909") : Brush("#FFFFFF"); } }
        public static SolidColorBrush BgHeader { get { return IsDarkMode ? Brush("#0F0F0F") : Brush("#F5F5F5"); } }
        public static SolidColorBrush BgCard { get { return IsDarkMode ? Brush("#141414") : Brush("#FAFAFA"); } }
        public static SolidColorBrush BgInput { get { return IsDarkMode ? Brush("#0A0A0A") : Brush("#FFFFFF"); } }
        public static SolidColorBrush BorderSubtle { get { return IsDarkMode ? Brush("#262626") : Brush("#D4D4D4"); } }
        public static SolidColorBrush BorderStrong { get { return IsDarkMode ? Brush("#444444") : Brush("#0A0A0A"); } }

        public static SolidColorBrush TextPrimary { get { return IsDarkMode ? Brush("#FFFFFF") : Brush("#0A0A0A"); } }
        public static SolidColorBrush TextSecondary { get { return IsDarkMode ? Brush("#A3A3A3") : Brush("#525252"); } }
        public static SolidColorBrush TextMuted { get { return IsDarkMode ? Brush("#737373") : Brush("#737373"); } }

        public static SolidColorBrush PrimaryBg { get { return IsDarkMode ? Brush("#FFFFFF") : Brush("#0A0A0A"); } }
        public static SolidColorBrush PrimaryHover { get { return IsDarkMode ? Brush("#E5E5E5") : Brush("#262626"); } }
        public static SolidColorBrush PrimaryFg { get { return IsDarkMode ? Brush("#0A0A0A") : Brush("#FFFFFF"); } }

        public static SolidColorBrush SecondaryBg { get { return IsDarkMode ? Brush("#1E1E1E") : Brush("#EAEAEA"); } }
        public static SolidColorBrush SecondaryHover { get { return IsDarkMode ? Brush("#2E2E2E") : Brush("#D4D4D4"); } }
        public static SolidColorBrush SecondaryFg { get { return IsDarkMode ? Brush("#FFFFFF") : Brush("#0A0A0A"); } }

        public static SolidColorBrush BadgeBg { get { return IsDarkMode ? Brush("#1A1A1A") : Brush("#EFEFEF"); } }
        public static SolidColorBrush BadgeFg { get { return IsDarkMode ? Brush("#E5E5E5") : Brush("#171717"); } }

        public static SolidColorBrush CopiedBg { get { return IsDarkMode ? Brush("#D4D4D4") : Brush("#262626"); } }
        public static SolidColorBrush CopiedFg { get { return IsDarkMode ? Brush("#000000") : Brush("#FFFFFF"); } }

        private static readonly Dictionary<string, SolidColorBrush> Cache = new Dictionary<string, SolidColorBrush>();

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b;
            if (!Cache.TryGetValue(hex, out b))
            {
                var color = (MediaColor)MediaColorConverter.ConvertFromString(hex);
                b = new SolidColorBrush(color);
                b.Freeze();
                Cache[hex] = b;
            }
            return b;
        }

        public static Button CreateButton(string text, SolidColorBrush bg, SolidColorBrush hoverBg, SolidColorBrush fg, double height, double fontSize, Thickness padding, bool bordered = false)
        {
            var btn = new Button
            {
                Content = text,
                Foreground = fg,
                Background = bg,
                BorderBrush = bordered ? BorderSubtle : bg,
                BorderThickness = new Thickness(bordered ? 1 : 0),
                Height = height,
                FontSize = fontSize,
                FontWeight = FontWeights.SemiBold,
                Padding = padding,
                Cursor = Cursors.Hand,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Center
            };

            var template = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border));
            borderFactory.Name = "bd";
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var cpFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            cpFactory.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cpFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(cpFactory);
            template.VisualTree = borderFactory;

            var hoverTrigger = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "bd"));
            template.Triggers.Add(hoverTrigger);

            var disabledTrigger = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "bd"));
            template.Triggers.Add(disabledTrigger);

            btn.Template = template;
            return btn;
        }

        public static Button CreateCaptionButton(string symbol, bool isClose)
        {
            var hoverBg = isClose ? Brush("#C81E1E") : SecondaryHover;
            var btn = new Button
            {
                Content = symbol,
                Foreground = TextSecondary,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Width = 44,
                Height = 34,
                FontSize = 11.5,
                Cursor = Cursors.Hand
            };

            var template = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            template.VisualTree = bd;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, hoverBg, "bd"));
            hover.Setters.Add(new Setter(Button.ForegroundProperty, isClose ? Brush("#FFFFFF") : TextPrimary));
            template.Triggers.Add(hover);

            btn.Template = template;
            WindowChrome.SetIsHitTestVisibleInChrome(btn, true);
            return btn;
        }

        public static TextBox CreateTextBox(string text, double height)
        {
            return new TextBox
            {
                Text = text ?? "",
                Height = height,
                Background = BgInput,
                Foreground = TextPrimary,
                CaretBrush = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 6, 11, 6),
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        public static PasswordBox CreatePasswordBox(double height)
        {
            return new PasswordBox
            {
                Height = height,
                Background = BgInput,
                Foreground = TextPrimary,
                CaretBrush = TextPrimary,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 6, 11, 6),
                FontSize = 13.5,
                VerticalContentAlignment = VerticalAlignment.Center
            };
        }

        public static void ApplyCustomChrome(Window win, bool resizable)
        {
            win.WindowStyle = WindowStyle.None;
            var chrome = new WindowChrome
            {
                CaptionHeight = 34,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = resizable ? new Thickness(5) : new Thickness(0),
                UseAeroCaptionButtons = false
            };
            WindowChrome.SetWindowChrome(win, chrome);
        }

        public static Border BuildCustomTitleBar(Window win, string titleText, bool showMinMax, out TextBlock guardLabel)
        {
            var bar = new Border
            {
                Background = BgMain,
                BorderBrush = BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Height = 34
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };

            var miniBadge = new Border
            {
                Background = PrimaryBg,
                CornerRadius = new CornerRadius(3),
                Width = 18,
                Height = 18,
                Margin = new Thickness(0, 0, 8, 0)
            };
            miniBadge.Child = new TextBlock
            {
                Text = "B1",
                Foreground = PrimaryFg,
                FontSize = 9,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            left.Children.Add(miniBadge);

            left.Children.Add(new TextBlock
            {
                Text = titleText,
                Foreground = TextPrimary,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            });

            guardLabel = new TextBlock
            {
                Text = "",
                Foreground = TextMuted,
                FontSize = 10.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            left.Children.Add(guardLabel);

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal };
            if (showMinMax)
            {
                var minBtn = CreateCaptionButton("─", false);
                minBtn.Click += delegate { win.WindowState = WindowState.Minimized; };
                right.Children.Add(minBtn);

                var maxBtn = CreateCaptionButton("□", false);
                maxBtn.Click += delegate
                {
                    win.WindowState = win.WindowState == WindowState.Maximized
                        ? WindowState.Normal
                        : WindowState.Maximized;
                };
                right.Children.Add(maxBtn);
            }

            var closeBtn = CreateCaptionButton("✕", true);
            closeBtn.Click += delegate { win.Close(); };
            right.Children.Add(closeBtn);

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);

            bar.Child = grid;
            return bar;
        }
    }

    public class MainWindow : Window
    {
        private readonly string _vaultPath;
        private readonly string _syncConfigPath;
        private SyncConfig _syncCfg;
        private VaultData _vault;
        private string _masterPassword;
        private bool _maskUsernames = false;
        private readonly HashSet<string> _revealedIds = new HashSet<string>();
        private string _screenGuardStatus = "Đang kích hoạt bảo vệ màn hình...";

        private readonly Border _outerFrame;
        private readonly Grid _chromeGrid;
        private readonly ContentControl _titleBarHost;
        private readonly ContentControl _rootContent;
        private TextBlock _titleGuardText;

        // Main screen references
        private TextBox _searchBox;
        private StackPanel _cardsPanel;
        private TextBlock _countText;
        private TextBlock _clipboardStatusText;
        private Button _toggleMaskUserBtn;

        // Lightweight TOTP updater (in-place text updates only, zero UI rebuild)
        private readonly DispatcherTimer _totpTimer;
        private readonly List<Action<int>> _totpUpdaters = new List<Action<int>>();

        // Clipboard auto-clear
        private readonly DispatcherTimer _clipboardTimer;
        private int _clipboardSecondsLeft = 0;
        private string _lastCopiedSecret = null;

        // Auto-lock after 5 minutes of inactivity
        private readonly DispatcherTimer _idleTimer;
        private DateTime _lastActivity = DateTime.UtcNow;
        private const int AutoLockMinutes = 5;

        public MainWindow()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string newPath = Path.Combine(exeDir, "b1n_vault.dat");
            string legacyPath = Path.Combine(exeDir, "vault.dat");
            _vaultPath = (!File.Exists(newPath) && File.Exists(legacyPath)) ? legacyPath : newPath;
            _syncConfigPath = Path.Combine(exeDir, "sync.cfg");
            _syncCfg = GistSyncHelper.LoadConfig(_syncConfigPath);

            Title = "B1n Password";
            Width = 980;
            Height = 680;
            MinWidth = 820;
            MinHeight = 540;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgMain;
            FontFamily = new MediaFontFamily("Segoe UI");

            Theme.ApplyCustomChrome(this, true);

            var icon = AppIconHelper.GetAppIcon();
            if (icon != null) Icon = icon;

            _outerFrame = new Border
            {
                Background = Theme.BgMain,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1)
            };

            _chromeGrid = new Grid();
            _chromeGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _chromeGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            _titleBarHost = new ContentControl();
            Grid.SetRow(_titleBarHost, 0);
            _chromeGrid.Children.Add(_titleBarHost);

            _rootContent = new ContentControl();
            Grid.SetRow(_rootContent, 1);
            _chromeGrid.Children.Add(_rootContent);

            _outerFrame.Child = _chromeGrid;
            Content = _outerFrame;

            RebuildTitleBar();

            SourceInitialized += delegate
            {
                _screenGuardStatus = ScreenGuard.ProtectWindow(this);
                if (_titleGuardText != null) _titleGuardText.Text = "•  " + _screenGuardStatus;
            };

            StateChanged += delegate
            {
                if (WindowState == WindowState.Maximized)
                {
                    _outerFrame.Margin = new Thickness(7);
                    _outerFrame.BorderThickness = new Thickness(0);
                }
                else
                {
                    _outerFrame.Margin = new Thickness(0);
                    _outerFrame.BorderThickness = new Thickness(1);
                }

                if (WindowState == WindowState.Minimized)
                {
                    _totpTimer.Stop();
                    ScreenGuard.TrimMemory();
                }
                else if (_vault != null && _totpUpdaters.Count > 0)
                {
                    UpdateTotpTexts();
                    _totpTimer.Start();
                }
            };

            _totpTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _totpTimer.Tick += delegate { UpdateTotpTexts(); };

            _clipboardTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _clipboardTimer.Tick += OnClipboardTimerTick;

            _idleTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
            _idleTimer.Tick += OnIdleTimerTick;
            _idleTimer.Start();

            PreviewMouseMove += delegate { _lastActivity = DateTime.UtcNow; };
            PreviewKeyDown += delegate { _lastActivity = DateTime.UtcNow; };
            Closing += delegate { ClearSensitiveClipboardIfNeeded(); };

            ShowAuthScreen();
        }

        private void RebuildTitleBar()
        {
            Background = Theme.BgMain;
            _outerFrame.Background = Theme.BgMain;
            _outerFrame.BorderBrush = Theme.BorderSubtle;
            _titleBarHost.Content = Theme.BuildCustomTitleBar(this, "B1n Password", true, out _titleGuardText);
            if (_titleGuardText != null) _titleGuardText.Text = "•  " + _screenGuardStatus;

            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) ScreenGuard.ApplyDarkDwmFrame(hwnd, Theme.IsDarkMode);
        }

        private void UpdateTotpTexts()
        {
            if (_totpUpdaters.Count == 0) return;
            int remaining = TotpHelper.GetRemainingSeconds(30);
            for (int i = 0; i < _totpUpdaters.Count; i++)
            {
                _totpUpdaters[i](remaining);
            }
        }

        private void OnIdleTimerTick(object sender, EventArgs e)
        {
            if (ScreenGuard.IsInspectionDetected())
            {
                LockVault(null);
                Environment.Exit(0);
                return;
            }
            if (_vault != null && (DateTime.UtcNow - _lastActivity).TotalMinutes >= AutoLockMinutes)
            {
                LockVault("Đã tự động khóa sau " + AutoLockMinutes + " phút không hoạt động.");
            }
        }

        private void OnClipboardTimerTick(object sender, EventArgs e)
        {
            _clipboardSecondsLeft--;
            if (_clipboardSecondsLeft <= 0)
            {
                _clipboardTimer.Stop();
                ClearSensitiveClipboardIfNeeded();
                if (_clipboardStatusText != null)
                {
                    _clipboardStatusText.Text = "Clipboard đã được tự động xóa để bảo mật.";
                    _clipboardStatusText.Foreground = Theme.TextMuted;
                }
            }
            else if (_clipboardStatusText != null)
            {
                _clipboardStatusText.Text = string.Format("Đã copy • Clipboard tự xóa sau {0}s", _clipboardSecondsLeft);
                _clipboardStatusText.Foreground = Theme.TextPrimary;
            }
        }

        private void ClearSensitiveClipboardIfNeeded()
        {
            try
            {
                if (!string.IsNullOrEmpty(_lastCopiedSecret) && Clipboard.ContainsText())
                {
                    if (Clipboard.GetText() == _lastCopiedSecret)
                    {
                        Clipboard.Clear();
                    }
                }
            }
            catch { }
            _lastCopiedSecret = null;
        }

        private void CopySecretWithFeedback(string secret, Button btn, string originalText)
        {
            if (string.IsNullOrEmpty(secret)) return;

            try
            {
                Clipboard.SetText(secret);
                _lastCopiedSecret = secret;
                _clipboardSecondsLeft = 15;
                _clipboardTimer.Stop();
                _clipboardTimer.Start();

                if (_clipboardStatusText != null)
                {
                    _clipboardStatusText.Text = "Đã copy • Clipboard tự xóa sau 15s";
                    _clipboardStatusText.Foreground = Theme.TextPrimary;
                }

                var origBg = btn.Background;
                var origFg = btn.Foreground;
                btn.Content = "✓ ĐÃ COPY";
                btn.Background = Theme.CopiedBg;
                btn.Foreground = Theme.CopiedFg;

                var resetTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
                resetTimer.Tick += delegate
                {
                    resetTimer.Stop();
                    btn.Content = originalText;
                    btn.Background = origBg;
                    btn.Foreground = origFg;
                };
                resetTimer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể copy vào clipboard: " + ex.Message, "B1n Password", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        // ============================================================
        // SCREEN 1: AUTH / FIRST-TIME SETUP
        // ============================================================
        private void ShowAuthScreen(string infoMessage = null)
        {
            _totpTimer.Stop();
            _totpUpdaters.Clear();
            RebuildTitleBar();

            bool isSetup = !File.Exists(_vaultPath);
            var outerGrid = new Grid { Background = Theme.BgMain };

            var themeToggle = Theme.CreateButton(
                Theme.IsDarkMode ? "◐ Sáng" : "◐ Tối",
                Theme.SecondaryBg,
                Theme.SecondaryHover,
                Theme.SecondaryFg,
                30,
                12,
                new Thickness(12, 0, 12, 0),
                true);
            themeToggle.HorizontalAlignment = HorizontalAlignment.Right;
            themeToggle.VerticalAlignment = VerticalAlignment.Top;
            themeToggle.Margin = new Thickness(0, 16, 20, 0);
            themeToggle.Click += delegate
            {
                Theme.IsDarkMode = !Theme.IsDarkMode;
                ShowAuthScreen(infoMessage);
            };
            outerGrid.Children.Add(themeToggle);

            var card = new Border
            {
                Background = Theme.BgCard,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(38, 32, 38, 32),
                Width = 450,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var stack = new StackPanel();

            var brandRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            var logoBox = new Border
            {
                Background = Theme.PrimaryBg,
                CornerRadius = new CornerRadius(7),
                Width = 36,
                Height = 36,
                Margin = new Thickness(0, 0, 12, 0)
            };
            logoBox.Child = new TextBlock
            {
                Text = "B1",
                Foreground = Theme.PrimaryFg,
                FontSize = 15,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            brandRow.Children.Add(logoBox);

            var brandText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brandText.Children.Add(new TextBlock
            {
                Text = "B1n Password",
                Foreground = Theme.TextPrimary,
                FontSize = 20,
                FontWeight = FontWeights.Bold
            });
            brandText.Children.Add(new TextBlock
            {
                Text = "AES-256  •  2FA AUTHENTICATOR  •  CHỐNG SHARE MÀN HÌNH",
                Foreground = Theme.TextMuted,
                FontSize = 9.5,
                FontWeight = FontWeights.SemiBold
            });
            brandRow.Children.Add(brandText);
            stack.Children.Add(brandRow);

            stack.Children.Add(new Border
            {
                Height = 1,
                Background = Theme.BorderSubtle,
                Margin = new Thickness(0, 0, 0, 18)
            });

            stack.Children.Add(new TextBlock
            {
                Text = isSetup ? "Thiết lập mật khẩu chính" : "Xác thực để mở khóa",
                Foreground = Theme.TextPrimary,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            });

            stack.Children.Add(new TextBlock
            {
                Text = isSetup
                    ? "Đặt mật khẩu chính để mã hóa toàn bộ tài khoản & mã 2FA. Không thể giải mã nếu không có mật khẩu này."
                    : "Nhập mật khẩu chính để truy cập kho tài khoản & mã 2FA của bạn.",
                Foreground = Theme.TextSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 18)
            });

            if (!string.IsNullOrEmpty(infoMessage))
            {
                var infoBorder = new Border
                {
                    Background = Theme.BadgeBg,
                    BorderBrush = Theme.BorderStrong,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 8, 12, 8),
                    Margin = new Thickness(0, 0, 0, 14)
                };
                infoBorder.Child = new TextBlock
                {
                    Text = infoMessage,
                    Foreground = Theme.TextPrimary,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap
                };
                stack.Children.Add(infoBorder);
            }

            stack.Children.Add(new TextBlock
            {
                Text = "MẬT KHẨU CHÍNH",
                Foreground = Theme.TextSecondary,
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var pwdBox = Theme.CreatePasswordBox(40);
            pwdBox.Margin = new Thickness(0, 0, 0, 14);
            stack.Children.Add(pwdBox);

            PasswordBox confirmBox = null;
            if (isSetup)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "XÁC NHẬN MẬT KHẨU CHÍNH",
                    Foreground = Theme.TextSecondary,
                    FontSize = 11,
                    FontWeight = FontWeights.Bold,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                confirmBox = Theme.CreatePasswordBox(40);
                confirmBox.Margin = new Thickness(0, 0, 0, 14);
                stack.Children.Add(confirmBox);
            }

            var errorText = new TextBlock
            {
                Foreground = Theme.TextPrimary,
                Background = Theme.BadgeBg,
                Padding = new Thickness(10, 7, 10, 7),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(errorText);

            var actionBtn = Theme.CreateButton(
                isSetup ? "TẠO KÉT & MÃ HÓA" : "MỞ KHÓA",
                Theme.PrimaryBg,
                Theme.PrimaryHover,
                Theme.PrimaryFg,
                42,
                13.5,
                new Thickness(16, 0, 16, 0));
            stack.Children.Add(actionBtn);

            var lockSyncBtn = Theme.CreateButton(
                "☁ Đồng bộ GitHub Gist",
                Theme.SecondaryBg,
                Theme.SecondaryHover,
                Theme.SecondaryFg,
                36,
                12.5,
                new Thickness(14, 0, 14, 0),
                true);
            lockSyncBtn.Margin = new Thickness(0, 10, 0, 0);
            lockSyncBtn.Click += delegate { OpenSyncDialog(); };
            stack.Children.Add(lockSyncBtn);

            if (isSetup)
            {
                var warnBox = new Border
                {
                    Background = Theme.BadgeBg,
                    BorderBrush = Theme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(12, 9, 12, 9),
                    Margin = new Thickness(0, 16, 0, 0)
                };
                warnBox.Child = new TextBlock
                {
                    Text = "Lưu ý: Mật khẩu chính không được lưu ở bất kỳ đâu. Nếu quên, dữ liệu đã mã hóa sẽ không thể khôi phục.",
                    Foreground = Theme.TextSecondary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap
                };
                stack.Children.Add(warnBox);
            }

            Action submit = delegate
            {
                errorText.Visibility = Visibility.Collapsed;
                string pwd = pwdBox.Password;

                if (string.IsNullOrEmpty(pwd))
                {
                    errorText.Text = "✕ Vui lòng nhập mật khẩu chính.";
                    errorText.Visibility = Visibility.Visible;
                    return;
                }

                if (isSetup)
                {
                    if (pwd.Length < 6)
                    {
                        errorText.Text = "✕ Mật khẩu chính cần ít nhất 6 ký tự.";
                        errorText.Visibility = Visibility.Visible;
                        return;
                    }
                    if (pwd != confirmBox.Password)
                    {
                        errorText.Text = "✕ Mật khẩu nhập lại không khớp.";
                        errorText.Visibility = Visibility.Visible;
                        return;
                    }

                    try
                    {
                        actionBtn.IsEnabled = false;
                        var newVault = new VaultData();
                        VaultCrypto.SaveVault(_vaultPath, newVault, pwd);
                        _vault = newVault;
                        _masterPassword = pwd;
                        _lastActivity = DateTime.UtcNow;
                        ShowVaultScreen();
                    }
                    catch (Exception ex)
                    {
                        actionBtn.IsEnabled = true;
                        errorText.Text = "✕ Không thể tạo két: " + ex.Message;
                        errorText.Visibility = Visibility.Visible;
                    }
                }
                else
                {
                    try
                    {
                        actionBtn.IsEnabled = false;
                        var loaded = VaultCrypto.LoadVault(_vaultPath, pwd);
                        _vault = loaded;
                        _masterPassword = pwd;
                        _lastActivity = DateTime.UtcNow;
                        ShowVaultScreen();
                    }
                    catch
                    {
                        actionBtn.IsEnabled = true;
                        errorText.Text = "✕ Sai mật khẩu chính hoặc file dữ liệu đã bị thay đổi.";
                        errorText.Visibility = Visibility.Visible;
                        pwdBox.Clear();
                        pwdBox.Focus();
                    }
                }
            };

            actionBtn.Click += delegate { submit(); };
            pwdBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.Key == Key.Enter)
                {
                    if (isSetup && confirmBox != null) confirmBox.Focus();
                    else submit();
                }
            };
            if (confirmBox != null)
            {
                confirmBox.KeyDown += delegate(object s, KeyEventArgs e)
                {
                    if (e.Key == Key.Enter) submit();
                };
            }

            card.Child = stack;
            outerGrid.Children.Add(card);
            _rootContent.Content = outerGrid;

            Dispatcher.BeginInvoke(new Action(delegate { pwdBox.Focus(); }), DispatcherPriority.Input);
        }

        // ============================================================
        // SCREEN 2: MAIN VAULT SCREEN
        // ============================================================
        private void ShowVaultScreen()
        {
            RebuildTitleBar();

            var mainGrid = new Grid { Background = Theme.BgMain };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Action Header
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Search/Toolbar
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // List
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Status bar

            // --- Action Header ---
            var headerBorder = new Border
            {
                Background = Theme.BgHeader,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(22, 12, 22, 12)
            };
            var headerGrid = new Grid();
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            var addBtn = Theme.CreateButton("+ Thêm tài khoản", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 34, 12.5, new Thickness(14, 0, 14, 0));
            addBtn.Margin = new Thickness(0, 0, 8, 0);
            addBtn.Click += delegate { OpenAccountDialog(null); };

            var import2FaBtn = Theme.CreateButton("+ Nhập Google Auth (2FA)", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(12, 0, 12, 0), true);
            import2FaBtn.Click += delegate { OpenImportTotpDialog(); };

            leftActions.Children.Add(addBtn);
            leftActions.Children.Add(import2FaBtn);
            Grid.SetColumn(leftActions, 0);
            headerGrid.Children.Add(leftActions);

            var rightActions = new StackPanel { Orientation = Orientation.Horizontal };

            var syncBtn = Theme.CreateButton(
                (_syncCfg != null && !string.IsNullOrEmpty(_syncCfg.GistId)) ? "☁ Sync ✓" : "☁ Sync",
                Theme.SecondaryBg,
                Theme.SecondaryHover,
                Theme.SecondaryFg,
                34,
                12,
                new Thickness(11, 0, 11, 0),
                true);
            syncBtn.Margin = new Thickness(0, 0, 8, 0);
            syncBtn.Click += delegate { OpenSyncDialog(); };

            var themeBtn = Theme.CreateButton(
                Theme.IsDarkMode ? "◐ Sáng" : "◐ Tối",
                Theme.SecondaryBg,
                Theme.SecondaryHover,
                Theme.SecondaryFg,
                34,
                12,
                new Thickness(11, 0, 11, 0),
                true);
            themeBtn.Margin = new Thickness(0, 0, 8, 0);
            themeBtn.Click += delegate
            {
                Theme.IsDarkMode = !Theme.IsDarkMode;
                ShowVaultScreen();
            };

            var changePwdBtn = Theme.CreateButton("Đổi MK chính", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(11, 0, 11, 0), true);
            changePwdBtn.Margin = new Thickness(0, 0, 8, 0);
            changePwdBtn.Click += delegate { OpenChangeMasterPasswordDialog(); };

            var lockBtn = Theme.CreateButton("Khóa", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(12, 0, 12, 0), true);
            lockBtn.Click += delegate { LockVault(null); };

            rightActions.Children.Add(syncBtn);
            rightActions.Children.Add(themeBtn);
            rightActions.Children.Add(changePwdBtn);
            rightActions.Children.Add(lockBtn);
            Grid.SetColumn(rightActions, 1);
            headerGrid.Children.Add(rightActions);

            headerBorder.Child = headerGrid;
            Grid.SetRow(headerBorder, 0);
            mainGrid.Children.Add(headerBorder);

            // --- Search & Mask Toggle Bar ---
            var toolbarGrid = new Grid { Margin = new Thickness(22, 14, 22, 8) };
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            toolbarGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var searchContainer = new Grid();
            _searchBox = Theme.CreateTextBox("", 36);
            _searchBox.TextChanged += delegate { RenderAccountList(); };
            var searchPlaceholder = new TextBlock
            {
                Text = "Tìm theo tên dịch vụ, tài khoản hoặc ghi chú...",
                Foreground = Theme.TextMuted,
                FontSize = 12.5,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            _searchBox.TextChanged += delegate
            {
                searchPlaceholder.Visibility = string.IsNullOrEmpty(_searchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            searchContainer.Children.Add(_searchBox);
            searchContainer.Children.Add(searchPlaceholder);
            Grid.SetColumn(searchContainer, 0);
            toolbarGrid.Children.Add(searchContainer);

            _toggleMaskUserBtn = Theme.CreateButton(
                _maskUsernames ? "● Đang che tài khoản" : "○ Che cả tài khoản",
                Theme.SecondaryBg,
                Theme.SecondaryHover,
                Theme.SecondaryFg,
                36,
                12,
                new Thickness(13, 0, 13, 0),
                true);
            _toggleMaskUserBtn.Margin = new Thickness(10, 0, 0, 0);
            _toggleMaskUserBtn.Click += delegate
            {
                _maskUsernames = !_maskUsernames;
                _toggleMaskUserBtn.Content = _maskUsernames ? "● Đang che tài khoản" : "○ Che cả tài khoản";
                RenderAccountList();
            };
            Grid.SetColumn(_toggleMaskUserBtn, 1);
            toolbarGrid.Children.Add(_toggleMaskUserBtn);

            Grid.SetRow(toolbarGrid, 1);
            mainGrid.Children.Add(toolbarGrid);

            // --- Account Cards List ---
            var scroll = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(22, 6, 22, 16)
            };
            _cardsPanel = new StackPanel();
            scroll.Content = _cardsPanel;
            Grid.SetRow(scroll, 2);
            mainGrid.Children.Add(scroll);

            // --- Status Bar ---
            var statusBorder = new Border
            {
                Background = Theme.BgHeader,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(22, 7, 22, 7)
            };
            var statusGrid = new Grid();
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _countText = new TextBlock
            {
                Foreground = Theme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_countText, 0);
            statusGrid.Children.Add(_countText);

            _clipboardStatusText = new TextBlock
            {
                Text = "Bấm Copy để sao chép nhanh • Tự xóa clipboard sau 20s",
                Foreground = Theme.TextMuted,
                FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_clipboardStatusText, 1);
            statusGrid.Children.Add(_clipboardStatusText);

            statusBorder.Child = statusGrid;
            Grid.SetRow(statusBorder, 3);
            mainGrid.Children.Add(statusBorder);

            _rootContent.Content = mainGrid;
            RenderAccountList();
        }

        private void RenderAccountList()
        {
            if (_cardsPanel == null || _vault == null) return;

            _totpTimer.Stop();
            _totpUpdaters.Clear();
            _cardsPanel.Children.Clear();

            string query = (_searchBox != null ? _searchBox.Text : "").Trim().ToLowerInvariant();

            var filtered = _vault.Accounts.Where(a =>
                string.IsNullOrEmpty(query) ||
                (a.Title ?? "").ToLowerInvariant().Contains(query) ||
                (a.Username ?? "").ToLowerInvariant().Contains(query) ||
                (a.Note ?? "").ToLowerInvariant().Contains(query)
            ).ToList();

            int totpCount = _vault.Accounts.Count(a => !string.IsNullOrWhiteSpace(a.TotpSecret));
            if (_countText != null)
            {
                _countText.Text = string.Format("Tổng: {0} tài khoản ({1} có 2FA)  •  AES-256  •  {2}",
                    _vault.Accounts.Count, totpCount, Path.GetFileName(_vaultPath));
            }

            if (filtered.Count == 0)
            {
                var emptyCard = new Border
                {
                    Background = Theme.BgCard,
                    BorderBrush = Theme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(30),
                    Margin = new Thickness(0, 14, 0, 0)
                };
                var emptyStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                emptyStack.Children.Add(new TextBlock
                {
                    Text = _vault.Accounts.Count == 0 ? "Chưa có tài khoản nào được lưu" : "Không tìm thấy tài khoản phù hợp",
                    Foreground = Theme.TextPrimary,
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 6)
                });
                emptyStack.Children.Add(new TextBlock
                {
                    Text = _vault.Accounts.Count == 0
                        ? "Bấm \"+ Thêm tài khoản\" hoặc \"+ Nhập Google Auth (2FA)\" ở phía trên để bắt đầu."
                        : "Thử tìm bằng từ khóa khác.",
                    Foreground = Theme.TextSecondary,
                    FontSize = 12.5,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                emptyCard.Child = emptyStack;
                _cardsPanel.Children.Add(emptyCard);
                return;
            }

            foreach (var acc in filtered)
            {
                _cardsPanel.Children.Add(BuildAccountCard(acc));
            }

            if (_totpUpdaters.Count > 0)
            {
                UpdateTotpTexts();
                _totpTimer.Start();
            }
        }

        private Border BuildAccountCard(AccountEntry acc)
        {
            bool isRevealed = _revealedIds.Contains(acc.Id);
            bool hasTotp = !string.IsNullOrWhiteSpace(acc.TotpSecret);

            var card = new Border
            {
                Background = Theme.BgCard,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(16, 13, 16, 13),
                Margin = new Thickness(0, 0, 0, 10)
            };

            var stack = new StackPanel();

            // Row 1: Title + Edit/Delete
            var topGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new TextBlock
            {
                Text = string.IsNullOrEmpty(acc.Title) ? "(Không tên)" : acc.Title,
                Foreground = Theme.TextPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold
            });
            if (hasTotp)
            {
                var twoFaTag = new Border
                {
                    Background = Theme.BadgeBg,
                    BorderBrush = Theme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(6, 1, 6, 1),
                    Margin = new Thickness(8, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                twoFaTag.Child = new TextBlock
                {
                    Text = "2FA",
                    Foreground = Theme.TextPrimary,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold
                };
                titleStack.Children.Add(twoFaTag);
            }
            if (!string.IsNullOrEmpty(acc.UpdatedAt))
            {
                titleStack.Children.Add(new TextBlock
                {
                    Text = "  •  " + acc.UpdatedAt,
                    Foreground = Theme.TextMuted,
                    FontSize = 11,
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            Grid.SetColumn(titleStack, 0);
            topGrid.Children.Add(titleStack);

            var actionStack = new StackPanel { Orientation = Orientation.Horizontal };
            var editBtn = Theme.CreateButton("Sửa", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 26, 11.5, new Thickness(10, 0, 10, 0), true);
            editBtn.Margin = new Thickness(0, 0, 6, 0);
            editBtn.Click += delegate { OpenAccountDialog(acc); };

            var delBtn = Theme.CreateButton("Xóa", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 26, 11.5, new Thickness(10, 0, 10, 0), true);
            delBtn.Click += delegate
            {
                var res = MessageBox.Show(
                    "Bạn có chắc muốn xóa tài khoản \"" + acc.Title + "\" không?",
                    "B1n Password",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (res == MessageBoxResult.Yes)
                {
                    _vault.Accounts.Remove(acc);
                    _revealedIds.Remove(acc.Id);
                    SaveVaultNow();
                    RenderAccountList();
                }
            };

            actionStack.Children.Add(editBtn);
            actionStack.Children.Add(delBtn);
            Grid.SetColumn(actionStack, 1);
            topGrid.Children.Add(actionStack);
            stack.Children.Add(topGrid);

            // Row 2: Tài khoản & Mật khẩu
            var fieldsGrid = new Grid();
            fieldsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fieldsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(14) });
            fieldsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Username
            var userPanel = new StackPanel();
            userPanel.Children.Add(new TextBlock
            {
                Text = "TÀI KHOẢN / EMAIL",
                Foreground = Theme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var userRow = new Grid();
            userRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            userRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var userBox = new Border
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Height = 34,
                Padding = new Thickness(10, 0, 10, 0)
            };
            userBox.Child = new TextBlock
            {
                Text = _maskUsernames && !isRevealed ? "••••••••••••" : (string.IsNullOrEmpty(acc.Username) ? "—" : acc.Username),
                Foreground = Theme.TextPrimary,
                FontSize = 13,
                FontFamily = new MediaFontFamily("Consolas"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(userBox, 0);
            userRow.Children.Add(userBox);

            var copyUserBtn = Theme.CreateButton("⧉ Copy TK", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 11.5, new Thickness(11, 0, 11, 0), true);
            copyUserBtn.Margin = new Thickness(6, 0, 0, 0);
            copyUserBtn.MinWidth = 88;
            copyUserBtn.IsEnabled = !string.IsNullOrEmpty(acc.Username);
            copyUserBtn.Click += delegate { CopySecretWithFeedback(acc.Username, copyUserBtn, "⧉ Copy TK"); };
            Grid.SetColumn(copyUserBtn, 1);
            userRow.Children.Add(copyUserBtn);

            userPanel.Children.Add(userRow);
            Grid.SetColumn(userPanel, 0);
            fieldsGrid.Children.Add(userPanel);

            // Password
            var pwdPanel = new StackPanel();
            pwdPanel.Children.Add(new TextBlock
            {
                Text = isRevealed ? "MẬT KHẨU (ĐANG HIỆN)" : "MẬT KHẨU (ĐANG CHE)",
                Foreground = Theme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            });

            var pwdRow = new Grid();
            pwdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pwdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pwdRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var pwdBox = new Border
            {
                Background = Theme.BgInput,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Height = 34,
                Padding = new Thickness(10, 0, 10, 0)
            };
            bool hasPwd = !string.IsNullOrEmpty(acc.Password);
            pwdBox.Child = new TextBlock
            {
                Text = !hasPwd ? "—" : (isRevealed ? acc.Password : "••••••••••••"),
                Foreground = Theme.TextPrimary,
                FontSize = (!hasPwd || isRevealed) ? 13 : 14.5,
                FontFamily = new MediaFontFamily("Consolas"),
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(pwdBox, 0);
            pwdRow.Children.Add(pwdBox);

            var revealBtn = Theme.CreateButton(isRevealed ? "Ẩn" : "Hiện", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 11.5, new Thickness(10, 0, 10, 0), true);
            revealBtn.Margin = new Thickness(6, 0, 0, 0);
            revealBtn.Click += delegate
            {
                if (_revealedIds.Contains(acc.Id)) _revealedIds.Remove(acc.Id);
                else _revealedIds.Add(acc.Id);
                RenderAccountList();
            };
            Grid.SetColumn(revealBtn, 1);
            pwdRow.Children.Add(revealBtn);

            var copyPwdBtn = Theme.CreateButton("⧉ Copy MK", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 34, 11.5, new Thickness(11, 0, 11, 0));
            copyPwdBtn.Margin = new Thickness(6, 0, 0, 0);
            copyPwdBtn.MinWidth = 90;
            copyPwdBtn.IsEnabled = hasPwd;
            copyPwdBtn.Click += delegate { CopySecretWithFeedback(acc.Password, copyPwdBtn, "⧉ Copy MK"); };
            Grid.SetColumn(copyPwdBtn, 2);
            pwdRow.Children.Add(copyPwdBtn);

            pwdPanel.Children.Add(pwdRow);
            Grid.SetColumn(pwdPanel, 2);
            fieldsGrid.Children.Add(pwdPanel);

            stack.Children.Add(fieldsGrid);

            // Row 3: 2FA / Google Authenticator TOTP row (when present)
            if (hasTotp)
            {
                var totpGrid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
                totpGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                totpGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                totpGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var totpBox = new Border
                {
                    Background = Theme.BgInput,
                    BorderBrush = Theme.BorderSubtle,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Height = 34,
                    Padding = new Thickness(10, 0, 10, 0)
                };
                var totpInner = new Grid();
                totpInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                totpInner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                totpInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                totpInner.Children.Add(new TextBlock
                {
                    Text = "2FA  ",
                    Foreground = Theme.TextMuted,
                    FontSize = 10.5,
                    FontWeight = FontWeights.Bold,
                    VerticalAlignment = VerticalAlignment.Center
                });

                var codeText = new TextBlock
                {
                    Text = "••• •••",
                    Foreground = Theme.TextPrimary,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    FontFamily = new MediaFontFamily("Consolas"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(codeText, 1);
                totpInner.Children.Add(codeText);

                var countdownText = new TextBlock
                {
                    Text = "30s",
                    Foreground = Theme.TextMuted,
                    FontSize = 11.5,
                    FontFamily = new MediaFontFamily("Consolas"),
                    VerticalAlignment = VerticalAlignment.Center
                };
                Grid.SetColumn(countdownText, 2);
                totpInner.Children.Add(countdownText);

                totpBox.Child = totpInner;
                Grid.SetColumn(totpBox, 0);
                totpGrid.Children.Add(totpBox);

                string secretCopy = acc.TotpSecret;
                bool showCode = isRevealed;
                _totpUpdaters.Add(delegate(int remaining)
                {
                    countdownText.Text = remaining.ToString().PadLeft(2, '0') + "s";
                    if (showCode)
                    {
                        codeText.Text = TotpHelper.FormatCode(TotpHelper.GenerateCode(secretCopy));
                    }
                    else
                    {
                        codeText.Text = "••• •••";
                    }
                });

                var copy2FaBtn = Theme.CreateButton("⧉ Copy 2FA", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 34, 11.5, new Thickness(12, 0, 12, 0));
                copy2FaBtn.Margin = new Thickness(6, 0, 0, 0);
                copy2FaBtn.MinWidth = 96;
                copy2FaBtn.Click += delegate
                {
                    string liveCode = TotpHelper.GenerateCode(secretCopy);
                    CopySecretWithFeedback(liveCode, copy2FaBtn, "⧉ Copy 2FA");
                };
                Grid.SetColumn(copy2FaBtn, 1);
                totpGrid.Children.Add(copy2FaBtn);

                stack.Children.Add(totpGrid);
            }

            if (!string.IsNullOrWhiteSpace(acc.Note))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = "Ghi chú: " + acc.Note,
                    Foreground = Theme.TextSecondary,
                    FontSize = 11.5,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 8, 0, 0)
                });
            }

            card.Child = stack;
            return card;
        }

        // ============================================================
        // HELPER: CREATE PROTECTED MONOCHROME MODAL WINDOW
        // ============================================================
        private Window CreateModalWindow(string title, double width, UIElement body)
        {
            var dlg = new Window
            {
                Title = title,
                Owner = this,
                Width = width,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Background = Theme.BgCard,
                FontFamily = new MediaFontFamily("Segoe UI")
            };
            Theme.ApplyCustomChrome(dlg, false);
            var icon = AppIconHelper.GetAppIcon();
            if (icon != null) dlg.Icon = icon;
            dlg.SourceInitialized += delegate { ScreenGuard.ProtectWindow(dlg); };

            var frame = new Border
            {
                Background = Theme.BgCard,
                BorderBrush = Theme.BorderStrong,
                BorderThickness = new Thickness(1)
            };
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            TextBlock unusedGuard;
            var bar = Theme.BuildCustomTitleBar(dlg, title, false, out unusedGuard);
            Grid.SetRow(bar, 0);
            grid.Children.Add(bar);

            var contentHost = new Border { Child = body };
            Grid.SetRow(contentHost, 1);
            grid.Children.Add(contentHost);

            frame.Child = grid;
            dlg.Content = frame;
            return dlg;
        }

        // ============================================================
        // MODAL: IMPORT GOOGLE AUTHENTICATOR (2FA)
        // ============================================================
        private void OpenImportTotpDialog()
        {
            var stack = new StackPanel { Margin = new Thickness(24, 18, 24, 22) };

            stack.Children.Add(new TextBlock
            {
                Text = "Nhập tài khoản từ Google Authenticator",
                Foreground = Theme.TextPrimary,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            var guideBox = new Border
            {
                Background = Theme.BadgeBg,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 0, 0, 14)
            };
            guideBox.Child = new TextBlock
            {
                Text = "Cách lấy từ điện thoại:\n1. Mở Google Authenticator → Menu (☰) → Chuyển tài khoản → Xuất tài khoản.\n2. Quét mã QR đó bằng Zalo/Camera để copy link (otpauth-migration://offline?data=...).\n3. Dán vào ô bên dưới (hoặc dán link otpauth://totp/... / mã khóa Base32 lẻ).",
                Foreground = Theme.TextSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap
            };
            stack.Children.Add(guideBox);

            stack.Children.Add(LabelText("LINK EXPORT GOOGLE AUTHENTICATOR HOẶC KHÓA 2FA"));
            var inputBox = Theme.CreateTextBox("", 86);
            inputBox.AcceptsReturn = true;
            inputBox.TextWrapping = TextWrapping.Wrap;
            inputBox.VerticalContentAlignment = VerticalAlignment.Top;
            inputBox.FontFamily = new MediaFontFamily("Consolas");
            inputBox.FontSize = 12;
            inputBox.Margin = new Thickness(0, 0, 0, 12);
            stack.Children.Add(inputBox);

            var err = new TextBlock
            {
                Foreground = Theme.TextPrimary,
                Background = Theme.BadgeBg,
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(err);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = Theme.CreateButton("Hủy", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 36, 12.5, new Thickness(16, 0, 16, 0), true);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);

            var importBtn = Theme.CreateButton("Nhập & Mã hóa", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 36, 12.5, new Thickness(16, 0, 16, 0));

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(importBtn);
            stack.Children.Add(btnRow);

            var dlg = CreateModalWindow("B1n Password — Nhập Google Authenticator", 500, stack);
            cancelBtn.Click += delegate { dlg.DialogResult = false; };
            importBtn.Click += delegate
            {
                err.Visibility = Visibility.Collapsed;
                try
                {
                    var items = TotpHelper.ParseInput(inputBox.Text);
                    if (items.Count == 0)
                    {
                        err.Text = "✕ Không tìm thấy tài khoản 2FA nào trong dữ liệu đã dán.";
                        err.Visibility = Visibility.Visible;
                        return;
                    }

                    string now = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                    int added = 0;
                    int updated = 0;

                    foreach (var item in items)
                    {
                        // Match existing account by title + username if already in vault
                        var existing = _vault.Accounts.FirstOrDefault(a =>
                            string.Equals(a.Title ?? "", item.Title ?? "", StringComparison.OrdinalIgnoreCase) &&
                            string.Equals(a.Username ?? "", item.Username ?? "", StringComparison.OrdinalIgnoreCase));

                        if (existing != null)
                        {
                            existing.TotpSecret = item.SecretBase32;
                            existing.UpdatedAt = now;
                            updated++;
                        }
                        else
                        {
                            _vault.Accounts.Insert(0, new AccountEntry
                            {
                                Id = Guid.NewGuid().ToString("N"),
                                Title = item.Title,
                                Username = item.Username,
                                Password = "",
                                TotpSecret = item.SecretBase32,
                                Note = "Nhập từ Google Authenticator",
                                UpdatedAt = now
                            });
                            added++;
                        }
                    }

                    SaveVaultNow();
                    RenderAccountList();
                    MessageBox.Show(
                        string.Format("Đã nhập thành công {0} tài khoản mới và cập nhật {1} tài khoản 2FA!", added, updated),
                        "B1n Password",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                    dlg.DialogResult = true;
                }
                catch (Exception ex)
                {
                    err.Text = "✕ " + ex.Message;
                    err.Visibility = Visibility.Visible;
                }
            };

            dlg.ShowDialog();
        }

        // ============================================================
        // MODAL: ADD / EDIT ACCOUNT
        // ============================================================
        private void OpenAccountDialog(AccountEntry existing)
        {
            bool isEdit = existing != null;

            var stack = new StackPanel { Margin = new Thickness(24, 18, 24, 22) };
            stack.Children.Add(new TextBlock
            {
                Text = isEdit ? "Chỉnh sửa tài khoản" : "Thêm tài khoản mới",
                Foreground = Theme.TextPrimary,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 14)
            });

            stack.Children.Add(LabelText("TÊN DỊCH VỤ / WEBSITE"));
            var titleBox = Theme.CreateTextBox(isEdit ? existing.Title : "", 36);
            titleBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(titleBox);

            stack.Children.Add(LabelText("TÀI KHOẢN / EMAIL / SĐT"));
            var userBox = Theme.CreateTextBox(isEdit ? existing.Username : "", 36);
            userBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(userBox);

            stack.Children.Add(LabelText("MẬT KHẨU"));
            var pwdGrid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            pwdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pwdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pwdGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var pwdHidden = Theme.CreatePasswordBox(36);
            if (isEdit && existing.Password != null) pwdHidden.Password = existing.Password;

            var pwdVisible = Theme.CreateTextBox(isEdit ? existing.Password : "", 36);
            pwdVisible.FontFamily = new MediaFontFamily("Consolas");
            pwdVisible.Visibility = Visibility.Collapsed;

            bool showingPlain = false;
            Grid.SetColumn(pwdHidden, 0);
            Grid.SetColumn(pwdVisible, 0);
            pwdGrid.Children.Add(pwdHidden);
            pwdGrid.Children.Add(pwdVisible);

            var toggleBtn = Theme.CreateButton("Hiện", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 36, 11.5, new Thickness(10, 0, 10, 0), true);
            toggleBtn.Margin = new Thickness(6, 0, 0, 0);
            toggleBtn.Click += delegate
            {
                showingPlain = !showingPlain;
                if (showingPlain)
                {
                    pwdVisible.Text = pwdHidden.Password;
                    pwdHidden.Visibility = Visibility.Collapsed;
                    pwdVisible.Visibility = Visibility.Visible;
                    toggleBtn.Content = "Ẩn";
                }
                else
                {
                    pwdHidden.Password = pwdVisible.Text;
                    pwdVisible.Visibility = Visibility.Collapsed;
                    pwdHidden.Visibility = Visibility.Visible;
                    toggleBtn.Content = "Hiện";
                }
            };
            Grid.SetColumn(toggleBtn, 1);
            pwdGrid.Children.Add(toggleBtn);

            var genBtn = Theme.CreateButton("Tạo MK", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 36, 11.5, new Thickness(10, 0, 10, 0), true);
            genBtn.Margin = new Thickness(6, 0, 0, 0);
            genBtn.Click += delegate
            {
                string generated = VaultCrypto.GenerateStrongPassword(16);
                pwdHidden.Password = generated;
                pwdVisible.Text = generated;
            };
            Grid.SetColumn(genBtn, 2);
            pwdGrid.Children.Add(genBtn);
            stack.Children.Add(pwdGrid);

            stack.Children.Add(LabelText("KHÓA 2FA / GOOGLE AUTHENTICATOR (TÙY CHỌN — BASE32 HOẶC OTPAUTH://)"));
            var totpBox = Theme.CreateTextBox(isEdit ? existing.TotpSecret : "", 36);
            totpBox.FontFamily = new MediaFontFamily("Consolas");
            totpBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(totpBox);

            stack.Children.Add(LabelText("GHI CHÚ (TÙY CHỌN)"));
            var noteBox = Theme.CreateTextBox(isEdit ? existing.Note : "", 58);
            noteBox.AcceptsReturn = true;
            noteBox.TextWrapping = TextWrapping.Wrap;
            noteBox.VerticalContentAlignment = VerticalAlignment.Top;
            noteBox.Margin = new Thickness(0, 0, 0, 14);
            stack.Children.Add(noteBox);

            var err = new TextBlock
            {
                Foreground = Theme.TextPrimary,
                Background = Theme.BadgeBg,
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 12,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 10)
            };
            stack.Children.Add(err);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = Theme.CreateButton("Hủy", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 36, 12.5, new Thickness(16, 0, 16, 0), true);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            var saveBtn = Theme.CreateButton("Lưu & Mã hóa", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 36, 12.5, new Thickness(16, 0, 16, 0));

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(saveBtn);
            stack.Children.Add(btnRow);

            var dlg = CreateModalWindow(isEdit ? "B1n Password — Sửa tài khoản" : "B1n Password — Thêm tài khoản", 470, stack);
            cancelBtn.Click += delegate { dlg.DialogResult = false; };
            saveBtn.Click += delegate
            {
                string t = titleBox.Text.Trim();
                string u = userBox.Text.Trim();
                string p = showingPlain ? pwdVisible.Text : pwdHidden.Password;
                string n = noteBox.Text.Trim();
                string rawTotp = totpBox.Text.Trim();
                string cleanTotp = "";

                if (string.IsNullOrEmpty(t))
                {
                    err.Text = "✕ Vui lòng nhập tên dịch vụ / website.";
                    err.Visibility = Visibility.Visible;
                    return;
                }

                if (!string.IsNullOrEmpty(rawTotp))
                {
                    try
                    {
                        var parsed = TotpHelper.ParseInput(rawTotp);
                        if (parsed.Count > 0) cleanTotp = parsed[0].SecretBase32;
                    }
                    catch (Exception ex)
                    {
                        err.Text = "✕ " + ex.Message;
                        err.Visibility = Visibility.Visible;
                        return;
                    }
                }

                if (string.IsNullOrEmpty(u) && string.IsNullOrEmpty(p) && string.IsNullOrEmpty(cleanTotp))
                {
                    err.Text = "✕ Vui lòng nhập ít nhất tài khoản, mật khẩu hoặc khóa 2FA.";
                    err.Visibility = Visibility.Visible;
                    return;
                }

                string now = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
                if (isEdit)
                {
                    existing.Title = t;
                    existing.Username = u;
                    existing.Password = p;
                    existing.TotpSecret = cleanTotp;
                    existing.Note = n;
                    existing.UpdatedAt = now;
                }
                else
                {
                    _vault.Accounts.Insert(0, new AccountEntry
                    {
                        Id = Guid.NewGuid().ToString("N"),
                        Title = t,
                        Username = u,
                        Password = p,
                        TotpSecret = cleanTotp,
                        Note = n,
                        UpdatedAt = now
                    });
                }

                SaveVaultNow();
                RenderAccountList();
                dlg.DialogResult = true;
            };

            dlg.ShowDialog();
        }

        // ============================================================
        // MODAL: CHANGE MASTER PASSWORD
        // ============================================================
        private void OpenChangeMasterPasswordDialog()
        {
            var stack = new StackPanel { Margin = new Thickness(24, 18, 24, 22) };
            stack.Children.Add(new TextBlock
            {
                Text = "Đổi mật khẩu chính",
                Foreground = Theme.TextPrimary,
                FontSize = 16.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 14)
            });

            stack.Children.Add(LabelText("MẬT KHẨU CHÍNH HIỆN TẠI"));
            var curBox = Theme.CreatePasswordBox(36);
            curBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(curBox);

            stack.Children.Add(LabelText("MẬT KHẨU CHÍNH MỚI"));
            var newBox = Theme.CreatePasswordBox(36);
            newBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(newBox);

            stack.Children.Add(LabelText("NHẬP LẠI MẬT KHẨU CHÍNH MỚI"));
            var confirmBox = Theme.CreatePasswordBox(36);
            confirmBox.Margin = new Thickness(0, 0, 0, 14);
            stack.Children.Add(confirmBox);

            var err = new TextBlock
            {
                Foreground = Theme.TextPrimary,
                Background = Theme.BadgeBg,
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 12,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 10)
            };
            stack.Children.Add(err);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = Theme.CreateButton("Hủy", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 36, 12.5, new Thickness(16, 0, 16, 0), true);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            var saveBtn = Theme.CreateButton("Cập nhật", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 36, 12.5, new Thickness(16, 0, 16, 0));

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(saveBtn);
            stack.Children.Add(btnRow);

            var dlg = CreateModalWindow("B1n Password — Đổi mật khẩu chính", 420, stack);
            cancelBtn.Click += delegate { dlg.DialogResult = false; };
            saveBtn.Click += delegate
            {
                if (curBox.Password != _masterPassword)
                {
                    err.Text = "✕ Mật khẩu chính hiện tại không đúng.";
                    err.Visibility = Visibility.Visible;
                    return;
                }
                if (newBox.Password.Length < 6)
                {
                    err.Text = "✕ Mật khẩu mới phải có ít nhất 6 ký tự.";
                    err.Visibility = Visibility.Visible;
                    return;
                }
                if (newBox.Password != confirmBox.Password)
                {
                    err.Text = "✕ Mật khẩu nhập lại không khớp.";
                    err.Visibility = Visibility.Visible;
                    return;
                }

                _masterPassword = newBox.Password;
                SaveVaultNow();
                MessageBox.Show("Đã đổi mật khẩu chính và mã hóa lại toàn bộ dữ liệu!", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Information);
                dlg.DialogResult = true;
            };

            dlg.ShowDialog();
        }

        private TextBlock LabelText(string text)
        {
            return new TextBlock
            {
                Text = text,
                Foreground = Theme.TextMuted,
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 4)
            };
        }

        private void OpenSyncDialog()
        {
            var stack = new StackPanel();

            var hint = new Border
            {
                Background = Theme.BadgeBg,
                BorderBrush = Theme.BorderSubtle,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 12)
            };
            hint.Child = new TextBlock
            {
                Text = "Đồng bộ Zero-Knowledge qua GitHub Private Gist chung với bản Web/iPhone (B1nTranPassword). Token được mã hóa bằng Windows DPAPI trên máy bạn.",
                Foreground = Theme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap
            };
            stack.Children.Add(hint);

            stack.Children.Add(LabelText("NỐI NHANH TỪ IPHONE / WEB (DÁN CHUỖI b1n-sync://...)"));
            var quickGrid = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            quickGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var quickBox = Theme.CreateTextBox("", 34);
            var fillBtn = Theme.CreateButton("Điền", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(12, 0, 12, 0), true);
            fillBtn.Margin = new Thickness(6, 0, 0, 0);
            Grid.SetColumn(quickBox, 0);
            Grid.SetColumn(fillBtn, 1);
            quickGrid.Children.Add(quickBox);
            quickGrid.Children.Add(fillBtn);
            stack.Children.Add(quickGrid);

            stack.Children.Add(LabelText("GITHUB TOKEN (CHỈ CẦN QUYỀN gist)"));
            var tokenBox = Theme.CreatePasswordBox(36);
            tokenBox.Password = _syncCfg != null ? (_syncCfg.Token ?? "") : "";
            tokenBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(tokenBox);

            stack.Children.Add(LabelText("GIST ID (ĐỂ TRỐNG ĐỂ TỰ TẠO SECRET GIST MỚI)"));
            var gistBox = Theme.CreateTextBox(_syncCfg != null ? (_syncCfg.GistId ?? "") : "", 36);
            gistBox.Margin = new Thickness(0, 0, 0, 10);
            stack.Children.Add(gistBox);

            var autoPushCheck = new CheckBox
            {
                Content = "Tự động đẩy lên Gist mỗi khi lưu thay đổi",
                IsChecked = _syncCfg != null ? _syncCfg.AutoPush : true,
                Foreground = Theme.TextPrimary,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 10)
            };
            stack.Children.Add(autoPushCheck);

            var statusText = new TextBlock
            {
                Text = (_syncCfg != null && !string.IsNullOrEmpty(_syncCfg.LastSync))
                    ? "Đồng bộ gần nhất: " + _syncCfg.LastSync
                    : "Chưa đồng bộ lần nào.",
                Foreground = Theme.TextSecondary,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            };
            stack.Children.Add(statusText);

            fillBtn.Click += delegate
            {
                string gid, tok;
                if (GistSyncHelper.TryParseQuickString(quickBox.Text, out gid, out tok))
                {
                    gistBox.Text = gid;
                    tokenBox.Password = tok;
                    quickBox.Text = "";
                }
                else
                {
                    MessageBox.Show("Chuỗi nối nhanh không hợp lệ (định dạng b1n-sync://GIST_ID|TOKEN).", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            };

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var copyQuickBtn = Theme.CreateButton("Copy mã nối iPhone", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(10, 0, 10, 0), true);
            copyQuickBtn.Margin = new Thickness(0, 0, 6, 0);
            var pullBtn = Theme.CreateButton("⤓ Tải về", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(12, 0, 12, 0), true);
            pullBtn.Margin = new Thickness(0, 0, 6, 0);
            var pushBtn = Theme.CreateButton("⤒ Đẩy lên", Theme.PrimaryBg, Theme.PrimaryHover, Theme.PrimaryFg, 34, 12, new Thickness(14, 0, 14, 0));
            pushBtn.Margin = new Thickness(0, 0, 6, 0);
            var closeBtn = Theme.CreateButton("Đóng", Theme.SecondaryBg, Theme.SecondaryHover, Theme.SecondaryFg, 34, 12, new Thickness(12, 0, 12, 0), true);

            btnRow.Children.Add(copyQuickBtn);
            btnRow.Children.Add(pullBtn);
            btnRow.Children.Add(pushBtn);
            btnRow.Children.Add(closeBtn);
            stack.Children.Add(btnRow);

            var dlg = CreateModalWindow("B1n Password — Đồng bộ GitHub Private Gist", 500, stack);
            closeBtn.Click += delegate { dlg.Close(); };

            Func<bool> saveLocalCfg = delegate
            {
                string tok = (tokenBox.Password ?? "").Trim();
                string gid = (gistBox.Text ?? "").Trim();
                if (string.IsNullOrEmpty(tok))
                {
                    MessageBox.Show("Vui lòng nhập GitHub Token (quyền gist).", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
                _syncCfg = new SyncConfig
                {
                    Token = tok,
                    GistId = gid,
                    AutoPush = autoPushCheck.IsChecked == true,
                    LastSync = _syncCfg != null ? _syncCfg.LastSync : ""
                };
                GistSyncHelper.SaveConfig(_syncConfigPath, _syncCfg);
                return true;
            };

            copyQuickBtn.Click += delegate
            {
                if (!saveLocalCfg()) return;
                if (string.IsNullOrEmpty(_syncCfg.GistId))
                {
                    MessageBox.Show("Hãy bấm 'Đẩy lên' trước để tạo Gist ID rồi mới copy mã nối sang iPhone.", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                CopySecretWithFeedback(GistSyncHelper.FormatQuickString(_syncCfg.GistId, _syncCfg.Token), copyQuickBtn, "Copy mã nối iPhone");
                statusText.Text = "Đã copy chuỗi b1n-sync:// (tự xóa clipboard sau 20s).";
            };

            pushBtn.Click += delegate
            {
                if (!saveLocalCfg()) return;
                try
                {
                    pushBtn.IsEnabled = false;
                    string newId = GistSyncHelper.PushVault(_syncCfg, _vaultPath);
                    GistSyncHelper.SaveConfig(_syncConfigPath, _syncCfg);
                    gistBox.Text = newId;
                    statusText.Text = "✓ Đã đẩy vault.dat lên GitHub Gist (" + _syncCfg.LastSync + ")";
                    if (_vault != null) ShowVaultScreen();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi đẩy lên Gist: " + ex.Message, "B1n Password", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    pushBtn.IsEnabled = true;
                }
            };

            pullBtn.Click += delegate
            {
                if (!saveLocalCfg()) return;
                try
                {
                    pullBtn.IsEnabled = false;
                    GistSyncHelper.PullVault(_syncCfg, _vaultPath);
                    GistSyncHelper.SaveConfig(_syncConfigPath, _syncCfg);
                    statusText.Text = "✓ Đã tải vault.dat mới nhất (" + _syncCfg.LastSync + ")";
                    if (_vault != null && !string.IsNullOrEmpty(_masterPassword))
                    {
                        try
                        {
                            _vault = VaultCrypto.LoadVault(_vaultPath, _masterPassword);
                            ShowVaultScreen();
                            MessageBox.Show("Đã tải và cập nhật danh sách tài khoản mới nhất từ Gist!", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        catch
                        {
                            LockVault("Kho tải từ Gist có mật khẩu chính khác. Hãy nhập lại để mở.");
                        }
                    }
                    else
                    {
                        ShowAuthScreen("Đã tải vault.dat từ Gist. Nhập mật khẩu chính để mở khóa.");
                    }
                    dlg.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi tải từ Gist: " + ex.Message, "B1n Password", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                finally
                {
                    pullBtn.IsEnabled = true;
                }
            };

            dlg.ShowDialog();
        }

        private void SaveVaultNow()
        {
            try
            {
                VaultCrypto.SaveVault(_vaultPath, _vault, _masterPassword);
                if (_syncCfg != null && _syncCfg.AutoPush && !string.IsNullOrEmpty(_syncCfg.Token) && !string.IsNullOrEmpty(_syncCfg.GistId))
                {
                    var cfgCopy = new SyncConfig
                    {
                        Token = _syncCfg.Token,
                        GistId = _syncCfg.GistId,
                        AutoPush = _syncCfg.AutoPush,
                        LastSync = _syncCfg.LastSync
                    };
                    string pathCopy = _vaultPath;
                    string cfgPathCopy = _syncConfigPath;
                    System.Threading.ThreadPool.QueueUserWorkItem(delegate
                    {
                        try
                        {
                            GistSyncHelper.PushVault(cfgCopy, pathCopy);
                            GistSyncHelper.SaveConfig(cfgPathCopy, cfgCopy);
                            Dispatcher.BeginInvoke(new Action(delegate { _syncCfg = cfgCopy; }));
                        }
                        catch { }
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi lưu file mã hóa: " + ex.Message, "B1n Password", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LockVault(string reason)
        {
            _vault = null;
            _masterPassword = null;
            _revealedIds.Clear();
            _totpTimer.Stop();
            _totpUpdaters.Clear();
            ClearSensitiveClipboardIfNeeded();
            _clipboardTimer.Stop();
            ShowAuthScreen(reason);
            ScreenGuard.TrimMemory();
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            if (ScreenGuard.IsInspectionDetected())
            {
                MessageBox.Show("Phát hiện trình gỡ lỗi / công cụ phân tích đang chạy. Đóng ứng dụng để bảo vệ dữ liệu.", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            var app = new Application();
            app.Run(new MainWindow());
        }
    }
}
