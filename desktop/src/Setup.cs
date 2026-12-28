using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using Microsoft.Win32;
using MediaColor = System.Windows.Media.Color;
using MediaColorConverter = System.Windows.Media.ColorConverter;
using MediaFontFamily = System.Windows.Media.FontFamily;

namespace B1nPasswordSetup
{
    public static class SetupCore
    {
        public const string AppName = "B1n Password";
        public const string AppExeName = "B1n Password.exe";
        public const string UninstallerName = "Uninstall.exe";
        public const string AppVersion = "1.0.0";
        public const string Publisher = "B1n";
        public const string UninstallRegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\B1nPassword";
        public const string EmbeddedResourceName = "B1nPassword.exe";

        public static string DefaultInstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    AppName);
            }
        }

        public static ImageSource GetSetupIcon()
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                using (Icon ico = Icon.ExtractAssociatedIcon(exePath))
                {
                    if (ico != null)
                    {
                        var src = Imaging.CreateBitmapSourceFromHIcon(
                            ico.Handle,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        src.Freeze();
                        return src;
                    }
                }
            }
            catch { }
            return null;
        }

        public static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            string dir = Path.GetDirectoryName(shortcutPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object shortcut = shellType.InvokeMember(
                    "CreateShortcut",
                    BindingFlags.InvokeMethod,
                    null,
                    shell,
                    new object[] { shortcutPath });

                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);

                Marshal.FinalReleaseComObject(shortcut);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        public static void Install(string installDir, bool createDesktopShortcut, bool createStartMenuShortcut)
        {
            if (string.IsNullOrWhiteSpace(installDir))
            {
                throw new ArgumentException("Thư mục cài đặt không hợp lệ.");
            }

            // Stop running app instance if any
            foreach (var proc in Process.GetProcessesByName("B1n Password"))
            {
                try
                {
                    proc.CloseMainWindow();
                    if (!proc.WaitForExit(2000)) proc.Kill();
                }
                catch { }
            }

            Directory.CreateDirectory(installDir);

            // 1. Extract embedded B1n Password.exe
            string targetExe = Path.Combine(installDir, AppExeName);
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream resStream = asm.GetManifestResourceStream(EmbeddedResourceName))
            {
                if (resStream == null)
                {
                    throw new InvalidOperationException("Không tìm thấy gói ứng dụng nhúng bên trong bộ cài.");
                }
                using (FileStream fs = File.Create(targetExe))
                {
                    resStream.CopyTo(fs);
                }
            }

            // 2. Copy self as Uninstall.exe into installDir (if not already running from there)
            string currentExe = asm.Location;
            string uninstallerPath = Path.Combine(installDir, UninstallerName);
            if (!string.Equals(Path.GetFullPath(currentExe), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(currentExe, uninstallerPath, true);
            }

            // 3. Create shortcuts
            if (createDesktopShortcut)
            {
                string desktopLnk = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                    AppName + ".lnk");
                CreateShortcut(desktopLnk, targetExe, installDir, "B1n Password — Quản lý mật khẩu an toàn");
            }

            if (createStartMenuShortcut)
            {
                string startMenuDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                    AppName);
                string appLnk = Path.Combine(startMenuDir, AppName + ".lnk");
                CreateShortcut(appLnk, targetExe, installDir, "B1n Password — Quản lý mật khẩu an toàn");
            }

            // 4. Register Windows Add/Remove Programs (HKCU - no admin required)
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallRegKey))
            {
                if (key != null)
                {
                    key.SetValue("DisplayName", AppName);
                    key.SetValue("DisplayVersion", AppVersion);
                    key.SetValue("Publisher", Publisher);
                    key.SetValue("DisplayIcon", targetExe + ",0");
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("UninstallString", "\"" + uninstallerPath + "\" /uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    long sizeKb = new FileInfo(targetExe).Length / 1024;
                    key.SetValue("EstimatedSize", (int)Math.Max(100, sizeKb), RegistryValueKind.DWord);
                }
            }
        }

        public static void Uninstall(string installDir, bool deleteVaultData)
        {
            foreach (var proc in Process.GetProcessesByName("B1n Password"))
            {
                try
                {
                    proc.CloseMainWindow();
                    if (!proc.WaitForExit(2000)) proc.Kill();
                }
                catch { }
            }

            // Remove shortcuts
            string desktopLnk = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                AppName + ".lnk");
            if (File.Exists(desktopLnk)) File.Delete(desktopLnk);

            string startMenuDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppName);
            if (Directory.Exists(startMenuDir))
            {
                try { Directory.Delete(startMenuDir, true); } catch { }
            }

            // Remove registry entry
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegKey, false); } catch { }

            // Remove app files
            if (!string.IsNullOrEmpty(installDir) && Directory.Exists(installDir))
            {
                string exePath = Path.Combine(installDir, AppExeName);
                if (File.Exists(exePath))
                {
                    try { File.Delete(exePath); } catch { }
                }

                if (deleteVaultData)
                {
                    string v1 = Path.Combine(installDir, "b1n_vault.dat");
                    string v2 = Path.Combine(installDir, "vault.dat");
                    if (File.Exists(v1)) try { File.Delete(v1); } catch { }
                    if (File.Exists(v2)) try { File.Delete(v2); } catch { }
                }

                // Schedule self-deletion of Uninstall.exe & folder if empty
                string selfPath = Assembly.GetExecutingAssembly().Location;
                if (selfPath.StartsWith(installDir, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        var psi = new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = string.Format("/C ping 127.0.0.1 -n 2 > nul & del /F /Q \"{0}\" & rmdir \"{1}\"", selfPath, installDir),
                            WindowStyle = ProcessWindowStyle.Hidden,
                            CreateNoWindow = true
                        };
                        Process.Start(psi);
                    }
                    catch { }
                }
                else
                {
                    string uninstPath = Path.Combine(installDir, UninstallerName);
                    if (File.Exists(uninstPath)) try { File.Delete(uninstPath); } catch { }
                    try
                    {
                        if (Directory.GetFileSystemEntries(installDir).Length == 0)
                        {
                            Directory.Delete(installDir, false);
                        }
                    }
                    catch { }
                }
            }
        }
    }

    public class SetupWindow : Window
    {
        private readonly SolidColorBrush _bgMain = Brush("#090909");
        private readonly SolidColorBrush _bgCard = Brush("#141414");
        private readonly SolidColorBrush _bgInput = Brush("#0A0A0A");
        private readonly SolidColorBrush _border = Brush("#2A2A2A");
        private readonly SolidColorBrush _textPrimary = Brush("#FFFFFF");
        private readonly SolidColorBrush _textSecondary = Brush("#A3A3A3");
        private readonly SolidColorBrush _textMuted = Brush("#737373");
        private readonly SolidColorBrush _primaryBg = Brush("#FFFFFF");
        private readonly SolidColorBrush _primaryHover = Brush("#E5E5E5");
        private readonly SolidColorBrush _primaryFg = Brush("#0A0A0A");
        private readonly SolidColorBrush _secondaryBg = Brush("#222222");
        private readonly SolidColorBrush _secondaryHover = Brush("#333333");

        private readonly ContentControl _contentHost;

        public SetupWindow(bool isUninstallMode)
        {
            string winTitle = isUninstallMode ? "Gỡ cài đặt B1n Password" : "Cài đặt B1n Password";
            Title = winTitle;
            Width = 520;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = _bgMain;
            FontFamily = new MediaFontFamily("Segoe UI");

            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 34,
                CornerRadius = new CornerRadius(0),
                GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(0),
                UseAeroCaptionButtons = false
            });

            var icon = SetupCore.GetSetupIcon();
            if (icon != null) Icon = icon;

            var outerFrame = new Border
            {
                Background = _bgMain,
                BorderBrush = _border,
                BorderThickness = new Thickness(1)
            };
            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Black custom title bar
            var bar = new Border
            {
                Background = _bgMain,
                BorderBrush = _border,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Height = 34
            };
            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var leftBar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            var miniB1 = new Border { Background = _primaryBg, CornerRadius = new CornerRadius(3), Width = 18, Height = 18, Margin = new Thickness(0, 0, 8, 0) };
            miniB1.Child = new TextBlock { Text = "B1", Foreground = _primaryFg, FontSize = 9, FontWeight = FontWeights.ExtraBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            leftBar.Children.Add(miniB1);
            leftBar.Children.Add(new TextBlock { Text = winTitle, Foreground = _textPrimary, FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(leftBar, 0);
            barGrid.Children.Add(leftBar);

            var closeBtn = new Button
            {
                Content = "✕",
                Foreground = _textSecondary,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Width = 44,
                Height = 34,
                FontSize = 11.5,
                Cursor = Cursors.Hand
            };
            var cTpl = new ControlTemplate(typeof(Button));
            var cBd = new FrameworkElementFactory(typeof(Border));
            cBd.Name = "bd";
            cBd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            var cCp = new FrameworkElementFactory(typeof(ContentPresenter));
            cCp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cCp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            cBd.AppendChild(cCp);
            cTpl.VisualTree = cBd;
            var cHover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            cHover.Setters.Add(new Setter(Border.BackgroundProperty, Brush("#C81E1E"), "bd"));
            cHover.Setters.Add(new Setter(Button.ForegroundProperty, _textPrimary));
            cTpl.Triggers.Add(cHover);
            closeBtn.Template = cTpl;
            WindowChrome.SetIsHitTestVisibleInChrome(closeBtn, true);
            closeBtn.Click += delegate { Close(); };
            Grid.SetColumn(closeBtn, 1);
            barGrid.Children.Add(closeBtn);
            bar.Child = barGrid;

            Grid.SetRow(bar, 0);
            rootGrid.Children.Add(bar);

            _contentHost = new ContentControl();
            Grid.SetRow(_contentHost, 1);
            rootGrid.Children.Add(_contentHost);

            outerFrame.Child = rootGrid;
            Content = outerFrame;

            if (isUninstallMode) ShowUninstallView();
            else ShowInstallView();
        }

        private static SolidColorBrush Brush(string hex)
        {
            var b = new SolidColorBrush((MediaColor)MediaColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private Button CreateBtn(string text, bool isPrimary, double height)
        {
            var bg = isPrimary ? _primaryBg : _secondaryBg;
            var hover = isPrimary ? _primaryHover : _secondaryHover;
            var fg = isPrimary ? _primaryFg : _textPrimary;

            var btn = new Button
            {
                Content = text,
                Foreground = fg,
                Background = bg,
                BorderBrush = isPrimary ? bg : _border,
                BorderThickness = new Thickness(isPrimary ? 0 : 1),
                Height = height,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(18, 0, 18, 0),
                Cursor = Cursors.Hand
            };

            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
            bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
            bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));

            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            var trig = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            trig.Setters.Add(new Setter(Border.BackgroundProperty, hover, "bd"));
            tpl.Triggers.Add(trig);

            btn.Template = tpl;
            return btn;
        }

        private UIElement BuildHeader(string subtitle)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 18) };
            var badge = new Border
            {
                Background = _primaryBg,
                CornerRadius = new CornerRadius(7),
                Width = 40,
                Height = 40,
                Margin = new Thickness(0, 0, 14, 0)
            };
            badge.Child = new TextBlock
            {
                Text = "B1",
                Foreground = _primaryFg,
                FontSize = 16,
                FontWeight = FontWeights.ExtraBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(badge);

            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            txt.Children.Add(new TextBlock
            {
                Text = "B1n Password Setup",
                Foreground = _textPrimary,
                FontSize = 20,
                FontWeight = FontWeights.Bold
            });
            txt.Children.Add(new TextBlock
            {
                Text = subtitle,
                Foreground = _textMuted,
                FontSize = 11.5
            });
            row.Children.Add(txt);
            return row;
        }

        private void ShowInstallView()
        {
            var outer = new Border
            {
                Background = _bgCard,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(18),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(26, 24, 26, 24)
            };

            var stack = new StackPanel();
            stack.Children.Add(BuildHeader("Phiên bản " + SetupCore.AppVersion + "  •  AES-256  •  Chống chia sẻ màn hình"));

            stack.Children.Add(new Border { Height = 1, Background = _border, Margin = new Thickness(0, 0, 0, 16) });

            stack.Children.Add(new TextBlock
            {
                Text = "THƯ MỤC CÀI ĐẶT",
                Foreground = _textMuted,
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 6)
            });

            var pathGrid = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pathGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var pathBox = new TextBox
            {
                Text = SetupCore.DefaultInstallDir,
                Height = 36,
                Background = _bgInput,
                Foreground = _textPrimary,
                CaretBrush = _textPrimary,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 6, 10, 6),
                FontSize = 13,
                VerticalContentAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(pathBox, 0);
            pathGrid.Children.Add(pathBox);

            var browseBtn = CreateBtn("Chọn...", false, 36);
            browseBtn.Margin = new Thickness(8, 0, 0, 0);
            browseBtn.Click += delegate
            {
                using (var dlg = new System.Windows.Forms.FolderBrowserDialog())
                {
                    dlg.Description = "Chọn thư mục cài đặt B1n Password";
                    dlg.SelectedPath = pathBox.Text;
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                    {
                        string chosen = dlg.SelectedPath;
                        if (!chosen.EndsWith(SetupCore.AppName, StringComparison.OrdinalIgnoreCase))
                        {
                            chosen = Path.Combine(chosen, SetupCore.AppName);
                        }
                        pathBox.Text = chosen;
                    }
                }
            };
            Grid.SetColumn(browseBtn, 1);
            pathGrid.Children.Add(browseBtn);
            stack.Children.Add(pathGrid);

            var cbDesktop = new CheckBox
            {
                Content = "Tạo biểu tượng (Shortcut) trên màn hình Desktop",
                IsChecked = true,
                Foreground = _textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var cbStartMenu = new CheckBox
            {
                Content = "Thêm B1n Password vào Start Menu",
                IsChecked = true,
                Foreground = _textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 8)
            };
            var cbLaunch = new CheckBox
            {
                Content = "Mở B1n Password ngay sau khi cài đặt xong",
                IsChecked = true,
                Foreground = _textPrimary,
                FontSize = 13,
                Margin = new Thickness(0, 0, 0, 20)
            };
            stack.Children.Add(cbDesktop);
            stack.Children.Add(cbStartMenu);
            stack.Children.Add(cbLaunch);

            var statusText = new TextBlock
            {
                Foreground = _textSecondary,
                FontSize = 12,
                TextWrapping = TextWrapping.Wrap,
                Visibility = Visibility.Collapsed,
                Margin = new Thickness(0, 0, 0, 12)
            };
            stack.Children.Add(statusText);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = CreateBtn("Hủy", false, 38);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { Close(); };

            var installBtn = CreateBtn("Cài đặt ngay", true, 38);
            installBtn.Click += delegate
            {
                try
                {
                    installBtn.IsEnabled = false;
                    string dir = pathBox.Text.Trim();
                    SetupCore.Install(dir, cbDesktop.IsChecked == true, cbStartMenu.IsChecked == true);
                    ShowDoneView(dir, cbLaunch.IsChecked == true);
                }
                catch (Exception ex)
                {
                    installBtn.IsEnabled = true;
                    statusText.Text = "✕ Lỗi cài đặt: " + ex.Message;
                    statusText.Visibility = Visibility.Visible;
                }
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(installBtn);
            stack.Children.Add(btnRow);

            outer.Child = stack;
            _contentHost.Content = outer;
        }

        private void ShowDoneView(string installDir, bool launchOnFinish)
        {
            var outer = new Border
            {
                Background = _bgCard,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(18),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(26, 24, 26, 24)
            };

            var stack = new StackPanel();
            stack.Children.Add(BuildHeader("Cài đặt hoàn tất"));
            stack.Children.Add(new Border { Height = 1, Background = _border, Margin = new Thickness(0, 0, 0, 16) });

            stack.Children.Add(new TextBlock
            {
                Text = "✓ Đã cài đặt B1n Password thành công!",
                Foreground = _textPrimary,
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 8)
            });

            stack.Children.Add(new TextBlock
            {
                Text = "Thư mục cài đặt:\n" + installDir,
                Foreground = _textSecondary,
                FontSize = 12.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 20)
            });

            var finishBtn = CreateBtn(launchOnFinish ? "Hoàn tất & Mở B1n Password" : "Hoàn tất", true, 40);
            finishBtn.HorizontalAlignment = HorizontalAlignment.Right;
            finishBtn.Click += delegate
            {
                if (launchOnFinish)
                {
                    string exe = Path.Combine(installDir, SetupCore.AppExeName);
                    if (File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo { FileName = exe, WorkingDirectory = installDir });
                    }
                }
                Close();
            };
            stack.Children.Add(finishBtn);

            outer.Child = stack;
            _contentHost.Content = outer;
        }

        private void ShowUninstallView()
        {
            string installDir = SetupCore.DefaultInstallDir;
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(SetupCore.UninstallRegKey))
                {
                    if (key != null)
                    {
                        var val = key.GetValue("InstallLocation") as string;
                        if (!string.IsNullOrEmpty(val)) installDir = val;
                    }
                }
            }
            catch { }

            var outer = new Border
            {
                Background = _bgCard,
                BorderBrush = _border,
                BorderThickness = new Thickness(1),
                Margin = new Thickness(18),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(26, 24, 26, 24)
            };

            var stack = new StackPanel();
            stack.Children.Add(BuildHeader("Gỡ cài đặt ứng dụng"));
            stack.Children.Add(new Border { Height = 1, Background = _border, Margin = new Thickness(0, 0, 0, 16) });

            stack.Children.Add(new TextBlock
            {
                Text = "Bạn có chắc muốn gỡ cài đặt B1n Password khỏi máy tính không?",
                Foreground = _textPrimary,
                FontSize = 13.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 14)
            });

            var cbDeleteVault = new CheckBox
            {
                Content = "Xóa luôn file dữ liệu mật khẩu đã lưu (b1n_vault.dat)",
                IsChecked = false,
                Foreground = _textSecondary,
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 20)
            };
            stack.Children.Add(cbDeleteVault);

            var btnRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var cancelBtn = CreateBtn("Hủy", false, 38);
            cancelBtn.Margin = new Thickness(0, 0, 8, 0);
            cancelBtn.Click += delegate { Close(); };

            var uninstBtn = CreateBtn("Gỡ cài đặt", true, 38);
            uninstBtn.Click += delegate
            {
                try
                {
                    SetupCore.Uninstall(installDir, cbDeleteVault.IsChecked == true);
                    MessageBox.Show("Đã gỡ cài đặt B1n Password thành công!", "B1n Password", MessageBoxButton.OK, MessageBoxImage.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi khi gỡ cài đặt: " + ex.Message, "B1n Password", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            btnRow.Children.Add(cancelBtn);
            btnRow.Children.Add(uninstBtn);
            stack.Children.Add(btnRow);

            outer.Child = stack;
            _contentHost.Content = outer;
        }
    }

    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool isUninstall = false;
            foreach (var arg in args)
            {
                if (string.Equals(arg, "/uninstall", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(arg, "--uninstall", StringComparison.OrdinalIgnoreCase))
                {
                    isUninstall = true;
                }
            }

            var app = new Application();
            app.Run(new SetupWindow(isUninstall));
        }
    }
}
