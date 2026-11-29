using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using ChromecastRemoteIR.Bluetooth;
using ChromecastRemoteIR.Database;
using ChromecastRemoteIR.Protocol;
using ChromecastRemoteIR.Storage;
using Microsoft.Win32;

namespace ChromecastRemoteIR.UI
{
    public sealed class MainWindow : Window
    {
        // Theme palette
        private static readonly Color BgWindow = Color.FromRgb(17, 19, 24);
        private static readonly Color BgCard = Color.FromRgb(26, 30, 38);
        private static readonly Color BgSurface = Color.FromRgb(33, 38, 49);
        private static readonly Color BgInput = Color.FromRgb(20, 24, 31);
        private static readonly Color BorderColor = Color.FromRgb(44, 51, 66);
        private static readonly Color AccentColor = Color.FromRgb(79, 140, 255);
        private static readonly Color SuccessColor = Color.FromRgb(34, 197, 94);
        private static readonly Color WarningColor = Color.FromRgb(245, 158, 11);
        private static readonly Color DangerColor = Color.FromRgb(239, 68, 68);
        private static readonly Color TextPrimary = Color.FromRgb(241, 245, 249);
        private static readonly Color TextMuted = Color.FromRgb(148, 163, 184);

        private readonly SolidColorBrush _brBgWindow;
        private readonly SolidColorBrush _brBgCard;
        private readonly SolidColorBrush _brBgSurface;
        private readonly SolidColorBrush _brBgInput;
        private readonly SolidColorBrush _brBorder;
        private readonly SolidColorBrush _brAccent;
        private readonly SolidColorBrush _brSuccess;
        private readonly SolidColorBrush _brWarning;
        private readonly SolidColorBrush _brDanger;
        private readonly SolidColorBrush _brTextPrimary;
        private readonly SolidColorBrush _brTextMuted;

        private readonly ChromecastRemoteBle _ble;
        private readonly DeviceProfileStore _deviceStore;
        private readonly HashSet<IrButtonSlot> _externallyDetectedIrSlots;
        private readonly Dictionary<IrButtonSlot, IrButtonConfig> _configs;
        private readonly Dictionary<IrButtonSlot, Button> _remoteButtons;
        private readonly Dictionary<IrButtonSlot, TextBlock> _remoteButtonBadges;
        private readonly Dictionary<IrButtonSlot, CheckBox> _suppressCheckBoxes;
        private readonly List<IrButtonSlot> _orderedSlots;

        private IrButtonSlot _selectedSlot;
        private bool _useMagicFifthButton;
        private bool _hasSavedProfileForConnectedRemote;
        private bool _isBusy;

        // Top bar controls
        private ComboBox _cbRemotes;
        private Button _btnRefresh;
        private Button _btnConnect;
        private Border _statusDot;
        private TextBlock _txtStatus;
        private TextBlock _txtRemoteMeta;

        // Left remote controls
        private TextBlock _txtProfileSyncNote;
        private CheckBox _chkMagicFifth;
        private Button _btnProgram;
        private Button _btnResetBle;
        private Button _btnSaveProfile;
        private Button _btnLoadProfile;
        private TextBlock _txtProgress;

        // Tab 1: Brand Setup
        private ComboBox _cbCategory;
        private TextBox _txtBrandSearch;
        private ListBox _lstBrands;
        private ComboBox _cbCodeSet;
        private Button _btnPrevCodeSet;
        private Button _btnNextCodeSet;
        private TextBlock _txtCodeSetDesc;
        private ComboBox _cbApplyScope;
        private Button _btnApplyBrand;
        private Button _btnApplyAndProgram;

        // Tab 2: Custom IR & Editor
        private TextBlock _txtSelectedBtnHeader;
        private Button _btnClearSelected;
        private ComboBox _cbCustomProtocol;
        private TextBox _txtAddrHex;
        private TextBox _txtCmdHex;
        private TextBox _txtSubHex;
        private TextBox _txtProntoHex;
        private CheckBox _chkProntoRepeat;
        private TextBox _txtRawHex;
        private ListBox _lstFlipperSignals;
        private List<FlipperSignalEntry> _flipperEntries;
        private TextBlock _txtPacketSummary;
        private TextBox _txtPacketHex;

        // Tab 3: Suppress & Diagnostics
        private TextBox _txtLog;

        public MainWindow()
        {
            _brBgWindow = Freeze(new SolidColorBrush(BgWindow));
            _brBgCard = Freeze(new SolidColorBrush(BgCard));
            _brBgSurface = Freeze(new SolidColorBrush(BgSurface));
            _brBgInput = Freeze(new SolidColorBrush(BgInput));
            _brBorder = Freeze(new SolidColorBrush(BorderColor));
            _brAccent = Freeze(new SolidColorBrush(AccentColor));
            _brSuccess = Freeze(new SolidColorBrush(SuccessColor));
            _brWarning = Freeze(new SolidColorBrush(WarningColor));
            _brDanger = Freeze(new SolidColorBrush(DangerColor));
            _brTextPrimary = Freeze(new SolidColorBrush(TextPrimary));
            _brTextMuted = Freeze(new SolidColorBrush(TextMuted));

            _ble = new ChromecastRemoteBle();
            _ble.OnLog = AppendLogThreadSafe;
            _ble.OnIrKeyEvent = HandleIrKeyEventThreadSafe;

            _deviceStore = new DeviceProfileStore();
            _externallyDetectedIrSlots = new HashSet<IrButtonSlot>();
            _configs = new Dictionary<IrButtonSlot, IrButtonConfig>();
            _remoteButtons = new Dictionary<IrButtonSlot, Button>();
            _remoteButtonBadges = new Dictionary<IrButtonSlot, TextBlock>();
            _suppressCheckBoxes = new Dictionary<IrButtonSlot, CheckBox>();
            _flipperEntries = new List<FlipperSignalEntry>();

            _orderedSlots = new List<IrButtonSlot>();
            _orderedSlots.Add(IrButtonSlot.Power);
            _orderedSlots.Add(IrButtonSlot.VolumeUp);
            _orderedSlots.Add(IrButtonSlot.VolumeDown);
            _orderedSlots.Add(IrButtonSlot.Mute);
            _orderedSlots.Add(IrButtonSlot.Input);

            InitEmptyConfigs();
            _selectedSlot = IrButtonSlot.Power;

            Title = "Chromecast Remote IR Configurator";
            Width = 1120;
            Height = 760;
            MinWidth = 980;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = _brBgWindow;
            Foreground = _brTextPrimary;
            FontFamily = new FontFamily("Segoe UI");

            ApplyDarkThemeResources();
            BuildVisualTree();
            RefreshBrandList();
            SelectSlot(IrButtonSlot.Power);

            Loaded += OnWindowLoaded;
            Closed += OnWindowClosed;
        }

        private static SolidColorBrush Freeze(SolidColorBrush brush)
        {
            brush.Freeze();
            return brush;
        }

        private void ApplyDarkThemeResources()
        {
            const string themeXaml = @"
<ResourceDictionary xmlns=""http://schemas.microsoft.com/winfx/2006/xaml/presentation""
                    xmlns:x=""http://schemas.microsoft.com/winfx/2006/xaml"">

    <Style TargetType=""TextBox"">
        <Setter Property=""CaretBrush"" Value=""#F1F5F9""/>
        <Setter Property=""SelectionBrush"" Value=""#4F8CFF""/>
    </Style>

    <Style TargetType=""ComboBoxItem"">
        <Setter Property=""Foreground"" Value=""#F1F5F9""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""HorizontalContentAlignment"" Value=""Left""/>
        <Setter Property=""VerticalContentAlignment"" Value=""Center""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBoxItem"">
                    <Border x:Name=""ItemBorder""
                            Background=""{TemplateBinding Background}""
                            Padding=""{TemplateBinding Padding}""
                            CornerRadius=""4""
                            SnapsToDevicePixels=""True"">
                        <ContentPresenter TextElement.Foreground=""{TemplateBinding Foreground}""
                                          HorizontalAlignment=""{TemplateBinding HorizontalContentAlignment}""
                                          VerticalAlignment=""{TemplateBinding VerticalContentAlignment}""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsHighlighted"" Value=""True"">
                            <Setter TargetName=""ItemBorder"" Property=""Background"" Value=""#2A3346""/>
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter TargetName=""ItemBorder"" Property=""Background"" Value=""#254070""/>
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter Property=""Foreground"" Value=""#64748B""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""ComboBox"">
        <Setter Property=""Foreground"" Value=""#F1F5F9""/>
        <Setter Property=""Background"" Value=""#14181F""/>
        <Setter Property=""BorderBrush"" Value=""#2C3342""/>
        <Setter Property=""BorderThickness"" Value=""1""/>
        <Setter Property=""SnapsToDevicePixels"" Value=""True""/>
        <Setter Property=""ScrollViewer.HorizontalScrollBarVisibility"" Value=""Auto""/>
        <Setter Property=""ScrollViewer.VerticalScrollBarVisibility"" Value=""Auto""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ComboBox"">
                    <Grid>
                        <ToggleButton x:Name=""ToggleButton""
                                      Focusable=""False""
                                      ClickMode=""Press""
                                      IsChecked=""{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"">
                            <ToggleButton.Template>
                                <ControlTemplate TargetType=""ToggleButton"">
                                    <Border x:Name=""BtnBorder""
                                            Background=""{Binding Background, RelativeSource={RelativeSource AncestorType=ComboBox}}""
                                            BorderBrush=""{Binding BorderBrush, RelativeSource={RelativeSource AncestorType=ComboBox}}""
                                            BorderThickness=""{Binding BorderThickness, RelativeSource={RelativeSource AncestorType=ComboBox}}""
                                            CornerRadius=""4""
                                            SnapsToDevicePixels=""True"">
                                        <Grid>
                                            <Grid.ColumnDefinitions>
                                                <ColumnDefinition Width=""*""/>
                                                <ColumnDefinition Width=""26""/>
                                            </Grid.ColumnDefinitions>
                                            <Path Grid.Column=""1""
                                                  HorizontalAlignment=""Center""
                                                  VerticalAlignment=""Center""
                                                  Fill=""#94A3B8""
                                                  Data=""M 0 0 L 4 4 L 8 0 Z""/>
                                        </Grid>
                                    </Border>
                                    <ControlTemplate.Triggers>
                                        <Trigger Property=""IsMouseOver"" Value=""True"">
                                            <Setter TargetName=""BtnBorder"" Property=""BorderBrush"" Value=""#4F8CFF""/>
                                        </Trigger>
                                        <Trigger Property=""IsChecked"" Value=""True"">
                                            <Setter TargetName=""BtnBorder"" Property=""BorderBrush"" Value=""#4F8CFF""/>
                                        </Trigger>
                                    </ControlTemplate.Triggers>
                                </ControlTemplate>
                            </ToggleButton.Template>
                        </ToggleButton>
                        <ContentPresenter x:Name=""ContentSite""
                                          IsHitTestVisible=""False""
                                          Content=""{TemplateBinding SelectionBoxItem}""
                                          ContentTemplate=""{TemplateBinding SelectionBoxItemTemplate}""
                                          ContentStringFormat=""{TemplateBinding SelectionBoxItemStringFormat}""
                                          Margin=""8,0,26,0""
                                          VerticalAlignment=""Center""
                                          HorizontalAlignment=""Left""
                                          TextElement.Foreground=""#F1F5F9""/>
                        <Popup x:Name=""PART_Popup""
                               Placement=""Bottom""
                               IsOpen=""{TemplateBinding IsDropDownOpen}""
                               AllowsTransparency=""True""
                               Focusable=""False""
                               PopupAnimation=""Slide"">
                            <Grid x:Name=""DropDown""
                                  SnapsToDevicePixels=""True""
                                  MinWidth=""{TemplateBinding ActualWidth}""
                                  MaxHeight=""{TemplateBinding MaxDropDownHeight}"">
                                <Border x:Name=""DropDownBorder""
                                        Background=""#1A1E26""
                                        BorderBrush=""#3B4559""
                                        BorderThickness=""1""
                                        CornerRadius=""6""
                                        Padding=""2""
                                        Margin=""0,2,0,0"">
                                    <ScrollViewer Margin=""2"" SnapsToDevicePixels=""True"">
                                        <ItemsPresenter KeyboardNavigation.DirectionalNavigation=""Contained""/>
                                    </ScrollViewer>
                                </Border>
                            </Grid>
                        </Popup>
                    </Grid>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsEnabled"" Value=""False"">
                            <Setter Property=""Foreground"" Value=""#64748B""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""ListBoxItem"">
        <Setter Property=""Foreground"" Value=""#F1F5F9""/>
        <Setter Property=""Background"" Value=""Transparent""/>
        <Setter Property=""Padding"" Value=""8,5""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""ListBoxItem"">
                    <Border x:Name=""LbBorder""
                            Background=""{TemplateBinding Background}""
                            Padding=""{TemplateBinding Padding}""
                            CornerRadius=""4""
                            SnapsToDevicePixels=""True"">
                        <ContentPresenter TextElement.Foreground=""{TemplateBinding Foreground}""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""LbBorder"" Property=""Background"" Value=""#242B3A""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter TargetName=""LbBorder"" Property=""Background"" Value=""#254070""/>
                            <Setter Property=""Foreground"" Value=""#FFFFFF""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

    <Style TargetType=""TabItem"">
        <Setter Property=""Foreground"" Value=""#94A3B8""/>
        <Setter Property=""Background"" Value=""#1A1E26""/>
        <Setter Property=""Padding"" Value=""10,6""/>
        <Setter Property=""Template"">
            <Setter.Value>
                <ControlTemplate TargetType=""TabItem"">
                    <Border x:Name=""TabBorder""
                            Background=""{TemplateBinding Background}""
                            BorderBrush=""#2C3342""
                            BorderThickness=""1,1,1,0""
                            CornerRadius=""6,6,0,0""
                            Padding=""{TemplateBinding Padding}""
                            Margin=""0,0,4,0"">
                        <ContentPresenter ContentSource=""Header""
                                          TextElement.Foreground=""{TemplateBinding Foreground}""
                                          HorizontalAlignment=""Center""
                                          VerticalAlignment=""Center""/>
                    </Border>
                    <ControlTemplate.Triggers>
                        <Trigger Property=""IsMouseOver"" Value=""True"">
                            <Setter TargetName=""TabBorder"" Property=""Background"" Value=""#212631""/>
                            <Setter Property=""Foreground"" Value=""#F1F5F9""/>
                        </Trigger>
                        <Trigger Property=""IsSelected"" Value=""True"">
                            <Setter TargetName=""TabBorder"" Property=""Background"" Value=""#262E3D""/>
                            <Setter TargetName=""TabBorder"" Property=""BorderBrush"" Value=""#4F8CFF""/>
                            <Setter Property=""Foreground"" Value=""#F1F5F9""/>
                        </Trigger>
                    </ControlTemplate.Triggers>
                </ControlTemplate>
            </Setter.Value>
        </Setter>
    </Style>

</ResourceDictionary>";

            ResourceDictionary dict = (ResourceDictionary)XamlReader.Parse(themeXaml);
            dict[SystemColors.WindowBrushKey] = _brBgCard;
            dict[SystemColors.ControlTextBrushKey] = _brTextPrimary;
            dict[SystemColors.HighlightBrushKey] = Freeze(new SolidColorBrush(Color.FromRgb(37, 64, 112)));
            dict[SystemColors.HighlightTextBrushKey] = Freeze(new SolidColorBrush(Colors.White));
            dict[SystemColors.InactiveSelectionHighlightBrushKey] = Freeze(new SolidColorBrush(Color.FromRgb(42, 51, 70)));
            dict[SystemColors.InactiveSelectionHighlightTextBrushKey] = _brTextPrimary;
            Resources.MergedDictionaries.Add(dict);
        }

        private void InitEmptyConfigs()
        {
            _configs.Clear();
            IrButtonSlot[] slots = new IrButtonSlot[]
            {
                IrButtonSlot.Power,
                IrButtonSlot.VolumeUp,
                IrButtonSlot.VolumeDown,
                IrButtonSlot.Mute,
                IrButtonSlot.Input
            };
            for (int i = 0; i < slots.Length; i++)
            {
                IrButtonConfig cfg = new IrButtonConfig();
                cfg.Slot = slots[i];
                cfg.Label = IrButtonConfig.GetSlotDisplayName(slots[i]);
                cfg.SourceDescription = "Not configured (BLE HID)";
                cfg.Payload = null;
                _configs[slots[i]] = cfg;
            }
        }

        private IrButtonSlot GetFifthSlot()
        {
            return _useMagicFifthButton ? IrButtonSlot.Magic : IrButtonSlot.Input;
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            AppendLog("Application started. Ready to discover paired Bluetooth LE remotes.");
            await RefreshRemotesAsync();
        }

        private void OnWindowClosed(object sender, EventArgs e)
        {
            _ble.Dispose();
        }

        private void BuildVisualTree()
        {
            Grid root = new Grid();
            root.Margin = new Thickness(16);
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border topBar = BuildTopConnectionBar();
            Grid.SetRow(topBar, 0);
            root.Children.Add(topBar);

            Grid mainBody = new Grid();
            mainBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });
            mainBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            mainBody.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            Grid.SetRow(mainBody, 2);
            root.Children.Add(mainBody);

            Border leftPanel = BuildLeftRemotePanel();
            Grid.SetColumn(leftPanel, 0);
            mainBody.Children.Add(leftPanel);

            TabControl rightTabs = BuildRightTabPanel();
            Grid.SetColumn(rightTabs, 2);
            mainBody.Children.Add(rightTabs);

            Content = root;
        }

        private Border BuildTopConnectionBar()
        {
            Border card = MakeCard(new Thickness(14, 12, 14, 12));
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lbl = new TextBlock();
            lbl.Text = "Paired Remote:";
            lbl.Foreground = _brTextMuted;
            lbl.VerticalAlignment = VerticalAlignment.Center;
            lbl.Margin = new Thickness(0, 0, 10, 0);
            Grid.SetRow(lbl, 0);
            Grid.SetColumn(lbl, 0);
            g.Children.Add(lbl);

            _cbRemotes = new ComboBox();
            _cbRemotes.Height = 32;
            _cbRemotes.DisplayMemberPath = "DisplayText";
            _cbRemotes.Margin = new Thickness(0, 0, 8, 0);
            StyleInput(_cbRemotes);
            Grid.SetRow(lbl, 0);
            Grid.SetRow(_cbRemotes, 0);
            Grid.SetColumn(_cbRemotes, 1);
            g.Children.Add(_cbRemotes);

            _btnRefresh = MakeButton("Refresh", false);
            _btnRefresh.Margin = new Thickness(0, 0, 8, 0);
            _btnRefresh.Click += async delegate { await RefreshRemotesAsync(); };
            Grid.SetRow(_btnRefresh, 0);
            Grid.SetColumn(_btnRefresh, 2);
            g.Children.Add(_btnRefresh);

            _btnConnect = MakeButton("Connect", true);
            _btnConnect.MinWidth = 110;
            _btnConnect.Margin = new Thickness(0, 0, 12, 0);
            _btnConnect.Click += async delegate { await ToggleConnectAsync(); };
            Grid.SetRow(_btnConnect, 0);
            Grid.SetColumn(_btnConnect, 3);
            g.Children.Add(_btnConnect);

            StackPanel statusPill = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _statusDot = new Border
            {
                Width = 10,
                Height = 10,
                CornerRadius = new CornerRadius(5),
                Background = _brWarning,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _txtStatus = new TextBlock
            {
                Text = "Disconnected",
                FontWeight = FontWeights.SemiBold,
                Foreground = _brTextPrimary,
                VerticalAlignment = VerticalAlignment.Center
            };
            statusPill.Children.Add(_statusDot);
            statusPill.Children.Add(_txtStatus);
            Grid.SetRow(statusPill, 0);
            Grid.SetColumn(statusPill, 4);
            g.Children.Add(statusPill);

            _txtRemoteMeta = new TextBlock
            {
                Text = "Pair your Chromecast / Google TV Remote in Windows Bluetooth Settings first, then press a button on the remote to wake it and click Connect.",
                Foreground = _brTextMuted,
                FontSize = 12,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(_txtRemoteMeta, 1);
            Grid.SetColumnSpan(_txtRemoteMeta, 5);
            g.Children.Add(_txtRemoteMeta);

            card.Child = g;
            return card;
        }

        private Border BuildLeftRemotePanel()
        {
            Border card = MakeCard(new Thickness(16));
            DockPanel dock = new DockPanel();

            StackPanel bottomActions = new StackPanel();
            DockPanel.SetDock(bottomActions, Dock.Bottom);

            _chkMagicFifth = new CheckBox
            {
                Content = "5th button uses Star / Magic keycode (0x0139) instead of Input (0x00B2)",
                Foreground = _brTextMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 10)
            };
            _chkMagicFifth.Checked += delegate { ToggleFifthButtonKeycode(true); };
            _chkMagicFifth.Unchecked += delegate { ToggleFifthButtonKeycode(false); };
            bottomActions.Children.Add(_chkMagicFifth);

            _btnProgram = MakeButton("Program Remote", true);
            _btnProgram.Height = 38;
            _btnProgram.FontWeight = FontWeights.SemiBold;
            _btnProgram.Margin = new Thickness(0, 0, 0, 8);
            _btnProgram.Click += async delegate { await ProgramRemoteAsync(); };
            bottomActions.Children.Add(_btnProgram);

            Grid secondaryRow = new Grid();
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            secondaryRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            secondaryRow.Margin = new Thickness(0, 0, 0, 8);

            _btnSaveProfile = MakeButton("Save Profile", false);
            _btnSaveProfile.Click += delegate { SaveProfile(); };
            Grid.SetColumn(_btnSaveProfile, 0);
            secondaryRow.Children.Add(_btnSaveProfile);

            _btnLoadProfile = MakeButton("Load Profile", false);
            _btnLoadProfile.Click += delegate { LoadProfile(); };
            Grid.SetColumn(_btnLoadProfile, 2);
            secondaryRow.Children.Add(_btnLoadProfile);
            bottomActions.Children.Add(secondaryRow);

            _btnResetBle = MakeButton("Reset All Buttons to BLE Only", false);
            _btnResetBle.Foreground = _brDanger;
            _btnResetBle.Click += async delegate { await ResetRemoteToBleAsync(); };
            bottomActions.Children.Add(_btnResetBle);

            _txtProgress = new TextBlock
            {
                Text = "Select a button on the remote to inspect or customize.",
                Foreground = _brTextMuted,
                FontSize = 11.5,
                Margin = new Thickness(0, 8, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            bottomActions.Children.Add(_txtProgress);

            dock.Children.Add(bottomActions);

            // Stylized Chromecast Remote body
            StackPanel header = new StackPanel();
            DockPanel.SetDock(header, Dock.Top);
            header.Children.Add(new TextBlock
            {
                Text = "Remote IR Buttons",
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            header.Children.Add(new TextBlock
            {
                Text = "Click any button below to edit its IR signal.",
                Foreground = _brTextMuted,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 6)
            });
            _txtProfileSyncNote = new TextBlock
            {
                Text = "Not connected. Connect a remote to auto-load its saved PC profile.",
                Foreground = _brTextMuted,
                FontSize = 11.5,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10)
            };
            header.Children.Add(_txtProfileSyncNote);
            dock.Children.Add(header);

            Border remoteBody = new Border
            {
                Background = _brBgInput,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1.5),
                CornerRadius = new CornerRadius(26),
                Padding = new Thickness(14, 16, 14, 16),
                VerticalAlignment = VerticalAlignment.Stretch
            };

            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel remoteStack = new StackPanel();

            // Decorative D-pad indicator
            Border dpadCircle = new Border
            {
                Width = 64,
                Height = 64,
                CornerRadius = new CornerRadius(32),
                Background = _brBgSurface,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12),
                Child = new TextBlock
                {
                    Text = "D-PAD\n(BLE)",
                    Foreground = _brTextMuted,
                    FontSize = 10,
                    TextAlignment = TextAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            remoteStack.Children.Add(dpadCircle);

            // Power + Input/Star row
            Grid topIrRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            topIrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topIrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            topIrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button btnPower = MakeRemoteSlotButton(IrButtonSlot.Power, "Power", "0x001A");
            Grid.SetColumn(btnPower, 0);
            topIrRow.Children.Add(btnPower);

            Button btnInput = MakeRemoteSlotButton(IrButtonSlot.Input, "Input / Star", "0x00B2");
            Grid.SetColumn(btnInput, 2);
            topIrRow.Children.Add(btnInput);
            remoteStack.Children.Add(topIrRow);

            // Volume Up, Volume Down, Mute stack
            Button btnVolUp = MakeRemoteSlotButton(IrButtonSlot.VolumeUp, "Volume Up (+)", "0x0018");
            btnVolUp.Margin = new Thickness(0, 0, 0, 8);
            remoteStack.Children.Add(btnVolUp);

            Button btnVolDn = MakeRemoteSlotButton(IrButtonSlot.VolumeDown, "Volume Down (-)", "0x0019");
            btnVolDn.Margin = new Thickness(0, 0, 0, 8);
            remoteStack.Children.Add(btnVolDn);

            Button btnMute = MakeRemoteSlotButton(IrButtonSlot.Mute, "Mute", "0x00A4");
            remoteStack.Children.Add(btnMute);

            sv.Content = remoteStack;
            remoteBody.Child = sv;
            dock.Children.Add(remoteBody);

            card.Child = dock;
            return card;
        }

        private Button MakeRemoteSlotButton(IrButtonSlot slot, string title, string codeText)
        {
            StackPanel content = new StackPanel();
            TextBlock tbTitle = new TextBlock
            {
                Text = string.Format("{0} ({1})", title, codeText),
                FontWeight = FontWeights.SemiBold,
                FontSize = 12,
                Foreground = _brTextPrimary
            };
            TextBlock tbBadge = new TextBlock
            {
                Text = "Not configured",
                FontSize = 11,
                Foreground = _brTextMuted,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 2, 0, 0)
            };
            content.Children.Add(tbTitle);
            content.Children.Add(tbBadge);

            Button btn = new Button
            {
                Content = content,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(10, 8, 10, 8),
                Background = _brBgSurface,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1.5),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            btn.Click += delegate
            {
                IrButtonSlot effective = (slot == IrButtonSlot.Input || slot == IrButtonSlot.Magic) ? GetFifthSlot() : slot;
                SelectSlot(effective);
            };

            _remoteButtons[slot] = btn;
            _remoteButtonBadges[slot] = tbBadge;
            return btn;
        }

        private TabControl BuildRightTabPanel()
        {
            TabControl tabs = new TabControl
            {
                Background = _brBgCard,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12)
            };

            tabs.Items.Add(MakeTabItem("Brand Setup", BuildBrandSetupTab()));
            tabs.Items.Add(MakeTabItem("Custom IR & Editor", BuildCustomIrTab()));
            tabs.Items.Add(MakeTabItem("IR Suppress & Diagnostics", BuildDiagnosticsTab()));
            return tabs;
        }

        private TabItem MakeTabItem(string header, UIElement content)
        {
            return new TabItem
            {
                Header = new TextBlock
                {
                    Text = header,
                    FontSize = 13,
                    FontWeight = FontWeights.SemiBold,
                    Padding = new Thickness(6, 3, 6, 3)
                },
                Content = content
            };
        }

        private UIElement BuildBrandSetupTab()
        {
            Grid g = new Grid { Margin = new Thickness(4) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Filter row
            Grid filterRow = new Grid();
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            filterRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _cbCategory = new ComboBox { Height = 32 };
            _cbCategory.Items.Add("All Categories");
            _cbCategory.Items.Add("TV");
            _cbCategory.Items.Add("Soundbar");
            _cbCategory.Items.Add("AV Receiver");
            _cbCategory.Items.Add("Projector / Monitor");
            _cbCategory.SelectedIndex = 0;
            StyleInput(_cbCategory);
            _cbCategory.SelectionChanged += delegate { RefreshBrandList(); };
            Grid.SetColumn(_cbCategory, 0);
            filterRow.Children.Add(_cbCategory);

            _txtBrandSearch = new TextBox { Height = 32, Padding = new Thickness(8, 5, 8, 5), ToolTip = "Search brand (e.g. Samsung, LG, Sony, Denon)" };
            StyleInput(_txtBrandSearch);
            _txtBrandSearch.TextChanged += delegate { RefreshBrandList(); };

            Grid searchWrap = new Grid();
            searchWrap.Children.Add(_txtBrandSearch);
            TextBlock placeholder = new TextBlock
            {
                Text = "Search brand name (e.g., Samsung, LG, Sony, TCL, Sonos, Denon)...",
                Foreground = _brTextMuted,
                IsHitTestVisible = false,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0)
            };
            _txtBrandSearch.TextChanged += delegate
            {
                placeholder.Visibility = string.IsNullOrEmpty(_txtBrandSearch.Text) ? Visibility.Visible : Visibility.Collapsed;
            };
            searchWrap.Children.Add(placeholder);
            Grid.SetColumn(searchWrap, 2);
            filterRow.Children.Add(searchWrap);

            Grid.SetRow(filterRow, 0);
            g.Children.Add(filterRow);

            // Brand list
            _lstBrands = new ListBox
            {
                Background = _brBgInput,
                Foreground = _brTextPrimary,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4)
            };
            _lstBrands.SelectionChanged += delegate { RefreshCodeSetsForSelectedBrand(); };
            Grid.SetRow(_lstBrands, 2);
            g.Children.Add(_lstBrands);

            // CodeSet + Scope + Apply card
            Border bottomCard = MakeCard(new Thickness(14));
            bottomCard.Background = _brBgSurface;
            StackPanel sp = new StackPanel();

            sp.Children.Add(new TextBlock { Text = "Code Set (if the first code doesn't control your device, cycle to Next):", Foreground = _brTextMuted, FontSize = 12, Margin = new Thickness(0, 0, 0, 6) });

            Grid csRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            csRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            csRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            csRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            csRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            csRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _cbCodeSet = new ComboBox { Height = 32, DisplayMemberPath = "Name" };
            StyleInput(_cbCodeSet);
            _cbCodeSet.SelectionChanged += delegate
            {
                IrCodeSet sel = _cbCodeSet.SelectedItem as IrCodeSet;
                _txtCodeSetDesc.Text = sel != null ? string.Format("[{0}] {1}", sel.CategoryDisplay, sel.Description) : "";
            };
            Grid.SetColumn(_cbCodeSet, 0);
            csRow.Children.Add(_cbCodeSet);

            _btnPrevCodeSet = MakeButton("< Prev", false);
            _btnPrevCodeSet.Click += delegate { CycleCodeSet(-1); };
            Grid.SetColumn(_btnPrevCodeSet, 2);
            csRow.Children.Add(_btnPrevCodeSet);

            _btnNextCodeSet = MakeButton("Next >", false);
            _btnNextCodeSet.Click += delegate { CycleCodeSet(1); };
            Grid.SetColumn(_btnNextCodeSet, 4);
            csRow.Children.Add(_btnNextCodeSet);
            sp.Children.Add(csRow);

            _txtCodeSetDesc = new TextBlock { Foreground = _brTextMuted, FontSize = 12, Margin = new Thickness(0, 0, 0, 10), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(_txtCodeSetDesc);

            Grid scopeRow = new Grid();
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            scopeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBlock lblScope = new TextBlock { Text = "Apply To:", Foreground = _brTextMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(lblScope, 0);
            scopeRow.Children.Add(lblScope);

            _cbApplyScope = new ComboBox { Height = 32 };
            _cbApplyScope.Items.Add("All 5 Buttons (Power, Vol+, Vol-, Mute, Input/Star)");
            _cbApplyScope.Items.Add("Power & Input/Star Only (e.g., TV)");
            _cbApplyScope.Items.Add("Volume+, Volume- & Mute Only (e.g., Soundbar / AVR)");
            _cbApplyScope.SelectedIndex = 0;
            StyleInput(_cbApplyScope);
            Grid.SetColumn(_cbApplyScope, 1);
            scopeRow.Children.Add(_cbApplyScope);

            _btnApplyBrand = MakeButton("Apply to Config", false);
            _btnApplyBrand.Click += delegate { ApplySelectedCodeSet(false); };
            Grid.SetColumn(_btnApplyBrand, 3);
            scopeRow.Children.Add(_btnApplyBrand);

            _btnApplyAndProgram = MakeButton("Apply & Program Now", true);
            _btnApplyAndProgram.Click += delegate { ApplySelectedCodeSet(true); };
            Grid.SetColumn(_btnApplyAndProgram, 5);
            scopeRow.Children.Add(_btnApplyAndProgram);

            sp.Children.Add(scopeRow);
            bottomCard.Child = sp;

            Grid.SetRow(bottomCard, 4);
            g.Children.Add(bottomCard);
            return g;
        }

        private UIElement BuildCustomIrTab()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel stack = new StackPanel { Margin = new Thickness(4) };

            // Header bar for selected button
            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtSelectedBtnHeader = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_txtSelectedBtnHeader, 0);
            hdr.Children.Add(_txtSelectedBtnHeader);

            _btnClearSelected = MakeButton("Clear Selected Button", false);
            _btnClearSelected.Foreground = _brDanger;
            _btnClearSelected.Click += delegate { ClearSelectedSlot(); };
            Grid.SetColumn(_btnClearSelected, 1);
            hdr.Children.Add(_btnClearSelected);
            stack.Children.Add(hdr);

            // Section 1: Protocol Generator
            Border genCard = MakeCard(new Thickness(12));
            genCard.Background = _brBgSurface;
            genCard.Margin = new Thickness(0, 0, 0, 10);
            StackPanel genSp = new StackPanel();
            genSp.Children.Add(new TextBlock { Text = "1. Protocol Generator", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });

            Grid genGrid = new Grid();
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            genGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _cbCustomProtocol = new ComboBox { Height = 30 };
            string[] protos = new string[] { "NEC", "NECext", "Samsung32", "Sony SIRC-12", "Sony SIRC-15", "Sony SIRC-20", "RC5", "RC6", "Panasonic Kaseikyo", "RCA", "JVC", "Sharp / Denon" };
            for (int i = 0; i < protos.Length; i++) _cbCustomProtocol.Items.Add(protos[i]);
            _cbCustomProtocol.SelectedIndex = 0;
            StyleInput(_cbCustomProtocol);
            Grid.SetColumn(_cbCustomProtocol, 0);
            genGrid.Children.Add(_cbCustomProtocol);

            _txtAddrHex = MakeLabeledInput("Addr (hex)", "04");
            Grid.SetColumn(_txtAddrHex, 2);
            genGrid.Children.Add(_txtAddrHex);

            _txtCmdHex = MakeLabeledInput("Cmd (hex)", "08");
            Grid.SetColumn(_txtCmdHex, 4);
            genGrid.Children.Add(_txtCmdHex);

            _txtSubHex = MakeLabeledInput("Ext/OEM", "00");
            Grid.SetColumn(_txtSubHex, 6);
            genGrid.Children.Add(_txtSubHex);

            Button btnGen = MakeButton("Generate & Assign", true);
            btnGen.Click += delegate { GenerateCustomProtocol(); };
            Grid.SetColumn(btnGen, 8);
            genGrid.Children.Add(btnGen);
            genSp.Children.Add(genGrid);
            genCard.Child = genSp;
            stack.Children.Add(genCard);

            // Section 2: Pronto Hex Converter
            Border prontoCard = MakeCard(new Thickness(12));
            prontoCard.Background = _brBgSurface;
            prontoCard.Margin = new Thickness(0, 0, 0, 10);
            StackPanel prontoSp = new StackPanel();
            prontoSp.Children.Add(new TextBlock { Text = "2. Pronto Hex Converter (0000 ...)", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });
            _txtProntoHex = new TextBox
            {
                Height = 62,
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(6)
            };
            StyleInput(_txtProntoHex);
            prontoSp.Children.Add(_txtProntoHex);

            Grid prontoBar = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            prontoBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            prontoBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _chkProntoRepeat = new CheckBox
            {
                Content = "Force Repeat mode when holding button (recommended for Vol+ / Vol-)",
                Foreground = _brTextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_chkProntoRepeat, 0);
            prontoBar.Children.Add(_chkProntoRepeat);

            Button btnPronto = MakeButton("Convert & Assign", true);
            btnPronto.Click += delegate { AssignProntoHex(); };
            Grid.SetColumn(btnPronto, 1);
            prontoBar.Children.Add(btnPronto);
            prontoSp.Children.Add(prontoBar);
            prontoCard.Child = prontoSp;
            stack.Children.Add(prontoCard);

            // Section 3: Flipper Zero .ir Importer
            Border flipperCard = MakeCard(new Thickness(12));
            flipperCard.Background = _brBgSurface;
            flipperCard.Margin = new Thickness(0, 0, 0, 10);
            StackPanel flipperSp = new StackPanel();

            Grid flipHdr = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            flipHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            flipHdr.Children.Add(new TextBlock { Text = "3. Flipper Zero .ir Importer", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

            Button btnOpenIr = MakeButton("Open .ir File...", false);
            btnOpenIr.Click += delegate { OpenFlipperIrFile(); };
            Grid.SetColumn(btnOpenIr, 1);
            flipHdr.Children.Add(btnOpenIr);

            Button btnAssignFlip = MakeButton("Assign Selected", false);
            btnAssignFlip.Click += delegate { AssignSelectedFlipperSignal(); };
            Grid.SetColumn(btnAssignFlip, 3);
            flipHdr.Children.Add(btnAssignFlip);

            Button btnAutoFlip = MakeButton("Auto-Map All", true);
            btnAutoFlip.Click += delegate { AutoMapAllFlipperSignals(); };
            Grid.SetColumn(btnAutoFlip, 5);
            flipHdr.Children.Add(btnAutoFlip);

            flipperSp.Children.Add(flipHdr);

            _lstFlipperSignals = new ListBox
            {
                Height = 86,
                Background = _brBgInput,
                Foreground = _brTextPrimary,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1)
            };
            flipperSp.Children.Add(_lstFlipperSignals);
            flipperCard.Child = flipperSp;
            stack.Children.Add(flipperCard);

            // Section 4: Raw Google IR_CODE Hex + Preview
            Border rawCard = MakeCard(new Thickness(12));
            rawCard.Background = _brBgSurface;
            StackPanel rawSp = new StackPanel();
            rawSp.Children.Add(new TextBlock { Text = "4. Raw Google IR_CODE Hex & Packet Inspector", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });

            Grid rawInputRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            rawInputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            rawInputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            rawInputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtRawHex = new TextBox { Height = 30, Padding = new Thickness(6, 4, 6, 4) };
            StyleInput(_txtRawHex);
            Grid.SetColumn(_txtRawHex, 0);
            rawInputRow.Children.Add(_txtRawHex);

            Button btnRawAssign = MakeButton("Decode & Assign", false);
            btnRawAssign.Click += delegate { AssignRawIrHex(); };
            Grid.SetColumn(btnRawAssign, 2);
            rawInputRow.Children.Add(btnRawAssign);
            rawSp.Children.Add(rawInputRow);

            _txtPacketSummary = new TextBlock { Foreground = _brTextMuted, FontSize = 12, Margin = new Thickness(0, 0, 0, 4), TextWrapping = TextWrapping.Wrap };
            rawSp.Children.Add(_txtPacketSummary);

            _txtPacketHex = new TextBox
            {
                IsReadOnly = true,
                Height = 56,
                TextWrapping = TextWrapping.Wrap,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(6)
            };
            StyleInput(_txtPacketHex);
            rawSp.Children.Add(_txtPacketHex);
            rawCard.Child = rawSp;
            stack.Children.Add(rawCard);

            sv.Content = stack;
            return sv;
        }

        private UIElement BuildDiagnosticsTab()
        {
            Grid g = new Grid { Margin = new Thickness(4) };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            Border suppressCard = MakeCard(new Thickness(12));
            suppressCard.Background = _brBgSurface;
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "Temporary IR Suppress (D343BFC4)",
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 4)
            });
            sp.Children.Add(new TextBlock
            {
                Text = "Checked buttons temporarily send Bluetooth HID instead of IR until disconnected or restored.",
                Foreground = _brTextMuted,
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 8),
                TextWrapping = TextWrapping.Wrap
            });

            WrapPanel checks = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            IrButtonSlot[] slots = new IrButtonSlot[] { IrButtonSlot.Power, IrButtonSlot.VolumeUp, IrButtonSlot.VolumeDown, IrButtonSlot.Mute, IrButtonSlot.Input };
            for (int i = 0; i < slots.Length; i++)
            {
                IrButtonSlot s = slots[i];
                CheckBox cb = new CheckBox
                {
                    Content = IrButtonConfig.GetSlotDisplayName(s),
                    Foreground = _brTextPrimary,
                    Margin = new Thickness(0, 0, 16, 4)
                };
                _suppressCheckBoxes[s] = cb;
                checks.Children.Add(cb);
            }
            sp.Children.Add(checks);

            StackPanel btnBar = new StackPanel { Orientation = Orientation.Horizontal };
            Button btnApplySupp = MakeButton("Apply Suppress List", true);
            btnApplySupp.Margin = new Thickness(0, 0, 8, 0);
            btnApplySupp.Click += async delegate { await ApplySuppressAsync(false); };
            btnBar.Children.Add(btnApplySupp);

            Button btnClearSupp = MakeButton("Restore All to IR Mode", false);
            btnClearSupp.Click += async delegate { await ApplySuppressAsync(true); };
            btnBar.Children.Add(btnClearSupp);
            sp.Children.Add(btnBar);

            suppressCard.Child = sp;
            Grid.SetRow(suppressCard, 0);
            g.Children.Add(suppressCard);

            // Log panel
            Border logCard = MakeCard(new Thickness(12));
            logCard.Background = _brBgSurface;
            DockPanel logDock = new DockPanel();

            Grid logHdr = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            logHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            logHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            logHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            logHdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            DockPanel.SetDock(logHdr, Dock.Top);

            logHdr.Children.Add(new TextBlock { Text = "BLE & Protocol Diagnostics Log", FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

            Button btnCopyLog = MakeButton("Copy Log", false);
            btnCopyLog.Click += delegate
            {
                if (!string.IsNullOrEmpty(_txtLog.Text))
                {
                    Clipboard.SetText(_txtLog.Text);
                }
            };
            Grid.SetColumn(btnCopyLog, 1);
            logHdr.Children.Add(btnCopyLog);

            Button btnClearLog = MakeButton("Clear", false);
            btnClearLog.Click += delegate { _txtLog.Clear(); };
            Grid.SetColumn(btnClearLog, 3);
            logHdr.Children.Add(btnClearLog);

            logDock.Children.Add(logHdr);

            _txtLog = new TextBox
            {
                IsReadOnly = true,
                TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                Padding = new Thickness(8)
            };
            StyleInput(_txtLog);
            logDock.Children.Add(_txtLog);
            logCard.Child = logDock;

            Grid.SetRow(logCard, 2);
            g.Children.Add(logCard);
            return g;
        }

        private Border MakeCard(Thickness padding)
        {
            return new Border
            {
                Background = _brBgCard,
                BorderBrush = _brBorder,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = padding
            };
        }

        private Button MakeButton(string text, bool primary)
        {
            return new Button
            {
                Content = text,
                Height = 32,
                Padding = new Thickness(12, 4, 12, 4),
                Background = primary ? _brAccent : _brBgSurface,
                Foreground = _brTextPrimary,
                BorderBrush = primary ? _brAccent : _brBorder,
                BorderThickness = new Thickness(1),
                Cursor = System.Windows.Input.Cursors.Hand
            };
        }

        private TextBox MakeLabeledInput(string hint, string initial)
        {
            TextBox tb = new TextBox
            {
                Height = 30,
                Text = initial,
                ToolTip = hint,
                Padding = new Thickness(6, 4, 6, 4)
            };
            StyleInput(tb);
            return tb;
        }

        private void StyleInput(Control ctrl)
        {
            ctrl.Background = _brBgInput;
            ctrl.Foreground = _brTextPrimary;
            ctrl.BorderBrush = _brBorder;
            ctrl.BorderThickness = new Thickness(1);
        }

        private void ToggleFifthButtonKeycode(bool useMagic)
        {
            IrButtonSlot oldSlot = _useMagicFifthButton ? IrButtonSlot.Magic : IrButtonSlot.Input;
            IrButtonSlot newSlot = useMagic ? IrButtonSlot.Magic : IrButtonSlot.Input;
            if (oldSlot == newSlot) return;

            IrButtonConfig oldCfg = _configs[oldSlot];
            _configs.Remove(oldSlot);

            IrButtonConfig newCfg = new IrButtonConfig();
            newCfg.Slot = newSlot;
            newCfg.Label = IrButtonConfig.GetSlotDisplayName(newSlot);
            newCfg.SourceDescription = oldCfg.SourceDescription;
            newCfg.Payload = oldCfg.Payload;
            _configs[newSlot] = newCfg;

            _useMagicFifthButton = useMagic;
            if (_selectedSlot == oldSlot)
            {
                _selectedSlot = newSlot;
            }
            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
        }

        private void SelectSlot(IrButtonSlot slot)
        {
            if (slot == IrButtonSlot.Magic && !_useMagicFifthButton) slot = IrButtonSlot.Input;
            if (slot == IrButtonSlot.Input && _useMagicFifthButton) slot = IrButtonSlot.Magic;

            _selectedSlot = slot;
            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
        }

        private void UpdateRemoteButtonVisuals()
        {
            IrButtonSlot fifth = GetFifthSlot();
            foreach (KeyValuePair<IrButtonSlot, Button> kvp in _remoteButtons)
            {
                IrButtonSlot uiKey = kvp.Key;
                IrButtonSlot cfgSlot = (uiKey == IrButtonSlot.Input) ? fifth : uiKey;
                IrButtonConfig cfg = _configs[cfgSlot];

                bool selected = (_selectedSlot == cfgSlot);
                bool extActive = !cfg.IsConfigured && _externallyDetectedIrSlots.Contains(cfgSlot);

                kvp.Value.BorderBrush = selected
                    ? _brAccent
                    : (cfg.IsConfigured ? _brSuccess : (extActive ? _brWarning : _brBorder));
                kvp.Value.Background = selected ? _brBgCard : _brBgSurface;

                TextBlock badge = _remoteButtonBadges[uiKey];
                if (cfg.IsConfigured)
                {
                    badge.Text = cfg.SourceDescription;
                    badge.Foreground = _brSuccess;
                }
                else if (extActive)
                {
                    badge.Text = "IR active on remote (programmed externally)";
                    badge.Foreground = _brWarning;
                }
                else
                {
                    badge.Text = "Not configured (BLE HID)";
                    badge.Foreground = _brTextMuted;
                }
            }

            if (_txtSelectedBtnHeader != null)
            {
                _txtSelectedBtnHeader.Text = string.Format("Editing Button: {0} (KeyCode 0x{1:X4})",
                    IrButtonConfig.GetSlotDisplayName(_selectedSlot), (ushort)_selectedSlot);
            }
        }

        private void UpdatePacketInspector()
        {
            if (_txtPacketSummary == null || _txtPacketHex == null) return;
            IrButtonConfig cfg;
            if (!_configs.TryGetValue(_selectedSlot, out cfg) || !cfg.IsConfigured)
            {
                _txtPacketSummary.Text = "No IR waveform assigned. This button will operate in standard Bluetooth HID mode.";
                _txtPacketHex.Text = "";
                return;
            }

            _txtPacketSummary.Text = string.Format("{0} — {1}", cfg.SourceDescription, cfg.Payload.Describe());
            _txtPacketHex.Text = cfg.Payload.ToHex();
        }

        private void RefreshBrandList()
        {
            IrDeviceCategory? cat = null;
            if (_cbCategory.SelectedIndex == 1) cat = IrDeviceCategory.TV;
            else if (_cbCategory.SelectedIndex == 2) cat = IrDeviceCategory.Soundbar;
            else if (_cbCategory.SelectedIndex == 3) cat = IrDeviceCategory.AVReceiver;
            else if (_cbCategory.SelectedIndex == 4) cat = IrDeviceCategory.Projector;

            string prevBrand = _lstBrands.SelectedItem as string;
            List<string> brands = IrDatabase.GetBrands(cat, _txtBrandSearch.Text);
            _lstBrands.ItemsSource = brands;

            if (prevBrand != null && brands.Contains(prevBrand))
            {
                _lstBrands.SelectedItem = prevBrand;
            }
            else if (brands.Count > 0)
            {
                _lstBrands.SelectedIndex = 0;
            }
            else
            {
                _cbCodeSet.ItemsSource = null;
                _txtCodeSetDesc.Text = "No matching brands found.";
            }
        }

        private void RefreshCodeSetsForSelectedBrand()
        {
            string brand = _lstBrands.SelectedItem as string;
            if (string.IsNullOrEmpty(brand))
            {
                _cbCodeSet.ItemsSource = null;
                _txtCodeSetDesc.Text = "";
                return;
            }

            IrDeviceCategory? cat = null;
            if (_cbCategory.SelectedIndex == 1) cat = IrDeviceCategory.TV;
            else if (_cbCategory.SelectedIndex == 2) cat = IrDeviceCategory.Soundbar;
            else if (_cbCategory.SelectedIndex == 3) cat = IrDeviceCategory.AVReceiver;
            else if (_cbCategory.SelectedIndex == 4) cat = IrDeviceCategory.Projector;

            List<IrCodeSet> sets = IrDatabase.GetCodeSetsForBrand(brand, cat);
            _cbCodeSet.ItemsSource = sets;
            if (sets.Count > 0)
            {
                _cbCodeSet.SelectedIndex = 0;
            }
        }

        private void CycleCodeSet(int delta)
        {
            if (_cbCodeSet.Items.Count <= 1) return;
            int idx = _cbCodeSet.SelectedIndex + delta;
            if (idx < 0) idx = _cbCodeSet.Items.Count - 1;
            if (idx >= _cbCodeSet.Items.Count) idx = 0;
            _cbCodeSet.SelectedIndex = idx;
        }

        private async void ApplySelectedCodeSet(bool programImmediately)
        {
            IrCodeSet cs = _cbCodeSet.SelectedItem as IrCodeSet;
            if (cs == null)
            {
                MessageBox.Show(this, "Please select a brand and code set first.", "No Code Set Selected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int scope = _cbApplyScope.SelectedIndex; // 0=All, 1=Power+Input, 2=Vol+Mute
            IrButtonSlot fifth = GetFifthSlot();
            int applied = 0;

            foreach (KeyValuePair<IrButtonSlot, IrCodePayload> kvp in cs.Codes)
            {
                bool isPowerOrInput = (kvp.Key == IrButtonSlot.Power || kvp.Key == IrButtonSlot.Input);
                if (scope == 1 && !isPowerOrInput) continue;
                if (scope == 2 && isPowerOrInput) continue;

                IrButtonSlot targetSlot = (kvp.Key == IrButtonSlot.Input) ? fifth : kvp.Key;
                _configs[targetSlot].Payload = kvp.Value;
                _configs[targetSlot].SourceDescription = string.Format("{0} ({1})", cs.Brand, cs.Name);
                applied++;
            }

            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
            _txtProgress.Text = string.Format("Applied {0} button(s) from {1} - {2}.", applied, cs.Brand, cs.Name);
            AppendLog(_txtProgress.Text);

            if (programImmediately)
            {
                await ProgramRemoteAsync();
            }
        }

        private void ClearSelectedSlot()
        {
            _configs[_selectedSlot].Payload = null;
            _configs[_selectedSlot].SourceDescription = "Not configured (BLE HID)";
            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
        }

        private void GenerateCustomProtocol()
        {
            try
            {
                uint addr = Convert.ToUInt32(_txtAddrHex.Text.Trim(), 16);
                uint cmd = Convert.ToUInt32(_txtCmdHex.Text.Trim(), 16);
                uint sub = string.IsNullOrWhiteSpace(_txtSubHex.Text) ? 0 : Convert.ToUInt32(_txtSubHex.Text.Trim(), 16);
                string proto = _cbCustomProtocol.SelectedItem as string ?? "NEC";

                IrCodePayload p;
                if (proto == "NEC") p = IrProtocolEncoder.EncodeNec((byte)(addr & 0xFF), (byte)(cmd & 0xFF));
                else if (proto == "NECext") p = IrProtocolEncoder.EncodeNecExt((byte)(addr & 0xFF), (byte)((addr >> 8) & 0xFF), (byte)(cmd & 0xFF));
                else if (proto == "Samsung32") p = IrProtocolEncoder.EncodeSamsung32((byte)(addr & 0xFF), (byte)(cmd & 0xFF));
                else if (proto == "Sony SIRC-12") p = IrProtocolEncoder.EncodeSonySirc(12, (int)(addr & 0x1F), (int)(cmd & 0x7F));
                else if (proto == "Sony SIRC-15") p = IrProtocolEncoder.EncodeSonySirc(15, (int)(addr & 0xFF), (int)(cmd & 0x7F));
                else if (proto == "Sony SIRC-20") p = IrProtocolEncoder.EncodeSonySirc(20, (int)(addr & 0x1FFF), (int)(cmd & 0x7F));
                else if (proto == "RC5") p = IrProtocolEncoder.EncodeRc5((int)(addr & 0x1F), (int)(cmd & 0x7F));
                else if (proto == "RC6") p = IrProtocolEncoder.EncodeRc6((int)(addr & 0xFF), (int)(cmd & 0xFF));
                else if (proto == "Panasonic Kaseikyo") p = IrProtocolEncoder.EncodePanasonicKaseikyo((ushort)(sub & 0xFFFF), (byte)(addr & 0xFF), (byte)((addr >> 8) & 0xFF), (byte)(cmd & 0xFF));
                else if (proto == "RCA") p = IrProtocolEncoder.EncodeRca((byte)(addr & 0x0F), (byte)(cmd & 0xFF));
                else if (proto == "JVC") p = IrProtocolEncoder.EncodeJvc((byte)(addr & 0xFF), (byte)(cmd & 0xFF));
                else p = IrProtocolEncoder.EncodeSharpDenon((byte)(addr & 0x1F), (byte)(cmd & 0xFF), (byte)(sub & 0x03));

                p.ToBytes();
                _configs[_selectedSlot].Payload = p;
                _configs[_selectedSlot].SourceDescription = string.Format("Custom {0} (0x{1:X}/0x{2:X})", proto, addr, cmd);
                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Protocol Generator Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AssignProntoHex()
        {
            try
            {
                IrCodePayload p = ProntoConverter.ParseProntoHex(_txtProntoHex.Text, _chkProntoRepeat.IsChecked == true, 33);
                _configs[_selectedSlot].Payload = p;
                _configs[_selectedSlot].SourceDescription = "Custom Pronto Hex";
                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Pronto Hex Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void OpenFlipperIrFile()
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "Open Flipper Zero IR File",
                Filter = "Flipper IR Files (*.ir)|*.ir|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                string content = File.ReadAllText(dlg.FileName, Encoding.UTF8);
                _flipperEntries = FlipperIrParser.Parse(content);
                _lstFlipperSignals.ItemsSource = _flipperEntries;
                _lstFlipperSignals.DisplayMemberPath = "Summary";
                if (_flipperEntries.Count > 0) _lstFlipperSignals.SelectedIndex = 0;
                AppendLog(string.Format("Loaded {0} signal(s) from {1}.", _flipperEntries.Count, Path.GetFileName(dlg.FileName)));
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Flipper .ir Parse Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AssignSelectedFlipperSignal()
        {
            FlipperSignalEntry entry = _lstFlipperSignals.SelectedItem as FlipperSignalEntry;
            if (entry == null)
            {
                MessageBox.Show(this, "Open a Flipper .ir file and select a signal first.", "No Signal Selected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            if (entry.Payload == null)
            {
                MessageBox.Show(this, "Selected signal could not be converted: " + entry.ParseError, "Unsupported Signal", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            _configs[_selectedSlot].Payload = entry.Payload;
            _configs[_selectedSlot].SourceDescription = string.Format("Flipper: {0}", entry.Name);
            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
        }

        private void AutoMapAllFlipperSignals()
        {
            if (_flipperEntries == null || _flipperEntries.Count == 0)
            {
                MessageBox.Show(this, "Open a Flipper .ir file first.", "No Signals Loaded", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int count = 0;
            IrButtonSlot fifth = GetFifthSlot();
            for (int i = 0; i < _flipperEntries.Count; i++)
            {
                FlipperSignalEntry e = _flipperEntries[i];
                if (e.Payload != null && e.SuggestedSlot.HasValue)
                {
                    IrButtonSlot target = e.SuggestedSlot.Value == IrButtonSlot.Input ? fifth : e.SuggestedSlot.Value;
                    _configs[target].Payload = e.Payload;
                    _configs[target].SourceDescription = string.Format("Flipper: {0}", e.Name);
                    count++;
                }
            }

            UpdateRemoteButtonVisuals();
            UpdatePacketInspector();
            MessageBox.Show(this, string.Format("Auto-mapped {0} signal(s) to remote buttons.", count), "Flipper Import", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void AssignRawIrHex()
        {
            try
            {
                IrCodePayload p = IrCodePayload.Parse(_txtRawHex.Text);
                _configs[_selectedSlot].Payload = p;
                _configs[_selectedSlot].SourceDescription = "Raw Google IR_CODE";
                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Raw IR_CODE Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveProfile()
        {
            SaveFileDialog dlg = new SaveFileDialog
            {
                Title = "Save Remote IR Profile",
                Filter = "JSON Profile (*.json)|*.json",
                FileName = "chromecast-remote-ir-profile.json"
            };
            if (dlg.ShowDialog(this) != true) return;

            RemoteProfile profile = new RemoteProfile();
            profile.UseMagicKeyForFifthButton = _useMagicFifthButton;
            foreach (KeyValuePair<IrButtonSlot, IrButtonConfig> kvp in _configs)
            {
                if (kvp.Value.IsConfigured)
                {
                    RemoteProfileButtonDto dto = new RemoteProfileButtonDto();
                    dto.Slot = kvp.Key.ToString();
                    dto.SourceDescription = kvp.Value.SourceDescription;
                    dto.IrCodeHex = kvp.Value.Payload.ToHex();
                    profile.Buttons.Add(dto);
                }
            }

            JavaScriptSerializer ser = new JavaScriptSerializer();
            File.WriteAllText(dlg.FileName, ser.Serialize(profile), Encoding.UTF8);
            AppendLog("Saved profile to " + dlg.FileName);
        }

        private void LoadProfile()
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "Load Remote IR Profile",
                Filter = "JSON Profile (*.json)|*.json|All Files (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                RemoteProfile profile = ser.Deserialize<RemoteProfile>(File.ReadAllText(dlg.FileName, Encoding.UTF8));
                if (profile == null) throw new InvalidDataException("Invalid JSON profile.");

                _chkMagicFifth.IsChecked = profile.UseMagicKeyForFifthButton;
                InitEmptyConfigs();
                if (_useMagicFifthButton)
                {
                    ToggleFifthButtonKeycode(true);
                }

                if (profile.Buttons != null)
                {
                    for (int i = 0; i < profile.Buttons.Count; i++)
                    {
                        RemoteProfileButtonDto dto = profile.Buttons[i];
                        IrButtonSlot slot;
                        if (Enum.TryParse<IrButtonSlot>(dto.Slot, true, out slot))
                        {
                            if ((slot == IrButtonSlot.Input && _useMagicFifthButton) ||
                                (slot == IrButtonSlot.Magic && !_useMagicFifthButton))
                            {
                                slot = GetFifthSlot();
                            }
                            if (_configs.ContainsKey(slot) && !string.IsNullOrWhiteSpace(dto.IrCodeHex))
                            {
                                _configs[slot].Payload = IrCodePayload.Parse(dto.IrCodeHex);
                                _configs[slot].SourceDescription = dto.SourceDescription ?? "Loaded Profile";
                            }
                        }
                    }
                }

                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();
                AppendLog("Loaded profile from " + dlg.FileName);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Load Profile Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task RefreshRemotesAsync()
        {
            if (_isBusy) return;
            SetBusy(true, "Scanning paired Bluetooth LE devices...");
            try
            {
                List<BleRemoteInfo> remotes = await _ble.DiscoverPairedRemotesAsync();
                _cbRemotes.ItemsSource = remotes;
                if (remotes.Count > 0)
                {
                    _cbRemotes.SelectedIndex = 0;
                }
            }
            catch (Exception ex)
            {
                AppendLog("Discovery error: " + ex.Message);
            }
            finally
            {
                SetBusy(false, "Ready.");
            }
        }

        private async Task ToggleConnectAsync()
        {
            if (_isBusy) return;

            if (_ble.IsConnected)
            {
                _ble.Disconnect();
                _hasSavedProfileForConnectedRemote = false;
                _externallyDetectedIrSlots.Clear();
                _btnConnect.Content = "Connect";
                _statusDot.Background = _brWarning;
                _txtStatus.Text = "Disconnected";
                _txtRemoteMeta.Text = "Disconnected from remote.";
                _txtProfileSyncNote.Text = "Not connected. Connect a remote to auto-load its saved PC profile.";
                _txtProfileSyncNote.Foreground = _brTextMuted;
                UpdateRemoteButtonVisuals();
                AppendLog("Disconnected.");
                return;
            }

            BleRemoteInfo selected = _cbRemotes.SelectedItem as BleRemoteInfo;
            if (selected == null)
            {
                MessageBox.Show(this, "No paired BLE remote selected. Pair your remote in Windows Bluetooth Settings first.", "No Device", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            SetBusy(true, "Connecting to " + selected.Name + "...");
            try
            {
                RemoteConnectionDetails details = await _ble.ConnectAsync(selected.DeviceId);
                _externallyDetectedIrSlots.Clear();
                await _ble.TryStartIrKeyEventMonitorAsync();

                _btnConnect.Content = "Disconnect";
                _statusDot.Background = _brSuccess;
                _txtStatus.Text = "Connected";

                string bat = details.BatteryPercent.HasValue ? string.Format("{0}%", details.BatteryPercent.Value) : "N/A";
                _txtRemoteMeta.Text = string.Format(
                    "Name: {0} | MAC: {1} | Battery: {2} | FW: {3} | Model: {4} | MaxPDU: {5} | Mode: {6}",
                    details.Name,
                    details.MacAddress,
                    bat,
                    details.FirmwareRevision ?? "N/A",
                    details.ModelNumber ?? "N/A",
                    details.MaxPduSize,
                    details.WriteMode);

                RestoreSavedProfileForConnectedRemote(details);
            }
            catch (Exception ex)
            {
                _statusDot.Background = _brDanger;
                _txtStatus.Text = "Connection failed";
                AppendLog("Connection error: " + ex.Message);
                MessageBox.Show(this, ex.Message, "BLE Connection Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        private async Task ProgramRemoteAsync()
        {
            if (_isBusy) return;
            if (!_ble.IsConnected)
            {
                MessageBox.Show(this, "Connect to your Chromecast / Google TV Remote first.", "Not Connected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            int activeCount = 0;
            foreach (IrButtonConfig c in _configs.Values)
            {
                if (c.IsConfigured) activeCount++;
            }
            if (activeCount == 0)
            {
                MessageBox.Show(this, "No IR buttons are configured yet. Select a brand or custom IR code first.", "Nothing to Program", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (!_hasSavedProfileForConnectedRemote && activeCount < 5)
            {
                MessageBoxResult res = MessageBox.Show(
                    this,
                    string.Format(
                        "Programming writes all 5 IR slots on the remote at once. Currently {0} of 5 button(s) are configured in this app.\n\n" +
                        "Any unconfigured buttons will be reset to Bluetooth HID (clearing codes previously installed by a Chromecast).\n\nContinue programming?",
                        activeCount),
                    "Confirm Partial Remote Programming",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);
                if (res != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            SetBusy(true, "Programming IR codes to remote...");
            try
            {
                Progress<string> prog = new Progress<string>(delegate(string msg)
                {
                    _txtProgress.Text = msg;
                });
                await _ble.ProgramButtonsAsync(_configs.Values, prog);
                SaveCurrentProfileForConnectedRemote(false);
                MessageBox.Show(this, string.Format("Successfully programmed {0} button(s) to the remote's IR flash memory.\nTest Power/Volume against your TV or Soundbar now!", activeCount),
                    "Programming Complete", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog("Program error: " + ex.Message);
                _txtProgress.Text = "Programming failed: " + ex.Message;
                MessageBox.Show(this, ex.Message, "Programming Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        private async Task ResetRemoteToBleAsync()
        {
            if (_isBusy) return;
            if (!_ble.IsConnected)
            {
                MessageBox.Show(this, "Connect to your Chromecast / Google TV Remote first.", "Not Connected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (MessageBox.Show(this, "Clear all stored IR codes on the remote so Power, Volume, Mute, and Input revert to standard Bluetooth HID?",
                "Confirm Reset", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            SetBusy(true, "Resetting remote to BLE HID mode...");
            try
            {
                Progress<string> prog = new Progress<string>(delegate(string msg) { _txtProgress.Text = msg; });
                await _ble.ResetToBluetoothOnlyAsync(prog);
                InitEmptyConfigs();
                if (_useMagicFifthButton) ToggleFifthButtonKeycode(true);
                SaveCurrentProfileForConnectedRemote(true);
                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();
            }
            catch (Exception ex)
            {
                AppendLog("Reset error: " + ex.Message);
                MessageBox.Show(this, ex.Message, "Reset Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        private async Task ApplySuppressAsync(bool clearAll)
        {
            if (_isBusy) return;
            if (!_ble.IsConnected)
            {
                MessageBox.Show(this, "Connect to your Chromecast / Google TV Remote first.", "Not Connected", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            List<IrButtonSlot> suppressed = new List<IrButtonSlot>();
            if (clearAll)
            {
                foreach (CheckBox cb in _suppressCheckBoxes.Values) cb.IsChecked = false;
            }
            else
            {
                IrButtonSlot fifth = GetFifthSlot();
                foreach (KeyValuePair<IrButtonSlot, CheckBox> kvp in _suppressCheckBoxes)
                {
                    if (kvp.Value.IsChecked == true)
                    {
                        suppressed.Add(kvp.Key == IrButtonSlot.Input ? fifth : kvp.Key);
                    }
                }
            }

            SetBusy(true, "Updating IR_SUPPRESS...");
            try
            {
                await _ble.SetSuppressedKeysAsync(suppressed);
                _txtProgress.Text = suppressed.Count == 0
                    ? "Restored all programmed buttons to IR mode."
                    : string.Format("Suppressed IR on {0} button(s) (temporary BLE HID).", suppressed.Count);
            }
            catch (Exception ex)
            {
                AppendLog("IR_SUPPRESS error: " + ex.Message);
                MessageBox.Show(this, ex.Message, "IR_SUPPRESS Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                SetBusy(false, null);
            }
        }

        private void RestoreSavedProfileForConnectedRemote(RemoteConnectionDetails details)
        {
            StoredDeviceProfile saved = _deviceStore.Load(details.MacAddress);
            if (saved != null)
            {
                _hasSavedProfileForConnectedRemote = true;
                InitEmptyConfigs();
                _chkMagicFifth.IsChecked = saved.UseMagicKeyForFifthButton;
                if (saved.UseMagicKeyForFifthButton != _useMagicFifthButton)
                {
                    ToggleFifthButtonKeycode(saved.UseMagicKeyForFifthButton);
                }

                int restoredCount = 0;
                if (saved.Buttons != null)
                {
                    for (int i = 0; i < saved.Buttons.Count; i++)
                    {
                        RemoteProfileButtonDto dto = saved.Buttons[i];
                        IrButtonSlot slot;
                        if (Enum.TryParse<IrButtonSlot>(dto.Slot, true, out slot))
                        {
                            if ((slot == IrButtonSlot.Input && _useMagicFifthButton) ||
                                (slot == IrButtonSlot.Magic && !_useMagicFifthButton))
                            {
                                slot = GetFifthSlot();
                            }
                            if (_configs.ContainsKey(slot) && !string.IsNullOrWhiteSpace(dto.IrCodeHex))
                            {
                                _configs[slot].Payload = IrCodePayload.Parse(dto.IrCodeHex);
                                _configs[slot].SourceDescription = dto.SourceDescription ?? "Saved Device Profile";
                                restoredCount++;
                            }
                        }
                    }
                }

                UpdateRemoteButtonVisuals();
                UpdatePacketInspector();

                string ts = FormatSavedTimestamp(saved.SavedAtUtc);
                if (saved.IsResetToBleOnly)
                {
                    _txtProfileSyncNote.Text = string.Format("Last known state for {0}: Reset to BLE-only ({1}).", details.MacAddress, ts);
                    _txtProfileSyncNote.Foreground = _brTextMuted;
                    _txtProgress.Text = "Connected. Loaded saved BLE-only state for this remote.";
                }
                else
                {
                    _txtProfileSyncNote.Text = string.Format("Restored saved profile for {0} ({1} button(s), flashed {2}).", details.MacAddress, restoredCount, ts);
                    _txtProfileSyncNote.Foreground = _brSuccess;
                    _txtProgress.Text = "Connected. Restored previously flashed profile from local device store.";
                }
                AppendLog(_txtProfileSyncNote.Text);
            }
            else
            {
                _hasSavedProfileForConnectedRemote = false;
                _txtProfileSyncNote.Text = "Remote IR flash is write-only over BLE, so pre-existing codes (e.g., from a Chromecast) cannot be read automatically. Programming saves your profile locally for future connects.";
                _txtProfileSyncNote.Foreground = _brWarning;
                _txtProgress.Text = "Connected. No local profile saved yet for this remote.";
                AppendLog("No saved local profile for " + details.MacAddress + "; IR flash on this hardware is write-only over BLE.");
            }
        }

        private void SaveCurrentProfileForConnectedRemote(bool isResetToBleOnly)
        {
            RemoteConnectionDetails details = _ble.CurrentDetails;
            if (details == null || string.IsNullOrEmpty(details.MacAddress))
            {
                return;
            }

            StoredDeviceProfile profile = new StoredDeviceProfile();
            profile.MacAddress = details.MacAddress;
            profile.DeviceName = details.Name;
            profile.ModelNumber = details.ModelNumber;
            profile.SavedAtUtc = DateTime.UtcNow.ToString("o");
            profile.UseMagicKeyForFifthButton = _useMagicFifthButton;
            profile.IsResetToBleOnly = isResetToBleOnly;

            if (!isResetToBleOnly)
            {
                foreach (KeyValuePair<IrButtonSlot, IrButtonConfig> kvp in _configs)
                {
                    if (kvp.Value.IsConfigured)
                    {
                        RemoteProfileButtonDto dto = new RemoteProfileButtonDto();
                        dto.Slot = kvp.Key.ToString();
                        dto.SourceDescription = kvp.Value.SourceDescription;
                        dto.IrCodeHex = kvp.Value.Payload.ToHex();
                        profile.Buttons.Add(dto);
                    }
                }
            }

            _deviceStore.Save(profile);
            _hasSavedProfileForConnectedRemote = true;
            _externallyDetectedIrSlots.Clear();
            UpdateRemoteButtonVisuals();

            string ts = FormatSavedTimestamp(profile.SavedAtUtc);
            if (isResetToBleOnly)
            {
                _txtProfileSyncNote.Text = string.Format("Last known state for {0}: Reset to BLE-only ({1}).", details.MacAddress, ts);
                _txtProfileSyncNote.Foreground = _brTextMuted;
            }
            else
            {
                _txtProfileSyncNote.Text = string.Format("Saved profile for {0} ({1} button(s), flashed {2}).", details.MacAddress, profile.Buttons.Count, ts);
                _txtProfileSyncNote.Foreground = _brSuccess;
            }
            AppendLog("Updated local device profile cache: " + _deviceStore.GetProfilePath(details.MacAddress));
        }

        private static string FormatSavedTimestamp(string savedAtUtc)
        {
            DateTime dt;
            if (!string.IsNullOrEmpty(savedAtUtc) && DateTime.TryParse(savedAtUtc, out dt))
            {
                return dt.ToLocalTime().ToString("g");
            }
            return savedAtUtc ?? "unknown time";
        }

        private void HandleIrKeyEventThreadSafe(IrButtonSlot slot, bool isDown)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<IrButtonSlot, bool>(HandleIrKeyEvent), slot, isDown);
                return;
            }
            HandleIrKeyEvent(slot, isDown);
        }

        private void HandleIrKeyEvent(IrButtonSlot slot, bool isDown)
        {
            if (!isDown) return;
            IrButtonSlot target = (slot == IrButtonSlot.Input || slot == IrButtonSlot.Magic) ? GetFifthSlot() : slot;
            IrButtonConfig cfg;
            if (_configs.TryGetValue(target, out cfg) && !cfg.IsConfigured)
            {
                if (_externallyDetectedIrSlots.Add(target))
                {
                    UpdateRemoteButtonVisuals();
                    AppendLog(string.Format("Detected active IR press on {0} (configured externally on device).",
                        IrButtonConfig.GetSlotDisplayName(target)));
                }
            }
        }

        private void SetBusy(bool busy, string progressText)
        {
            _isBusy = busy;
            _btnRefresh.IsEnabled = !busy;
            _btnConnect.IsEnabled = !busy;
            _btnProgram.IsEnabled = !busy;
            _btnResetBle.IsEnabled = !busy;
            _btnApplyAndProgram.IsEnabled = !busy;
            if (!string.IsNullOrEmpty(progressText))
            {
                _txtProgress.Text = progressText;
            }
        }

        private void AppendLogThreadSafe(string msg)
        {
            if (!Dispatcher.CheckAccess())
            {
                Dispatcher.BeginInvoke(new Action<string>(AppendLog), msg);
                return;
            }
            AppendLog(msg);
        }

        private void AppendLog(string msg)
        {
            if (_txtLog == null) return;
            string line = string.Format("[{0:HH:mm:ss}] {1}{2}", DateTime.Now, msg, Environment.NewLine);
            _txtLog.AppendText(line);
            _txtLog.ScrollToEnd();
        }
    }
}
