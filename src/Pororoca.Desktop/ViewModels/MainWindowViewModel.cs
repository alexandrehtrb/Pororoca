using System.Diagnostics;
using ReactiveUI.Primitives;
using System.Reflection;
using Avalonia.Threading;
using MsBox.Avalonia.Enums;
using Pororoca.Desktop.Controls;
using Pororoca.Desktop.ExportImport;
using Pororoca.Desktop.HotKeys;
using Pororoca.Desktop.Localization;
using Pororoca.Desktop.TextEditorConfig;
using Pororoca.Desktop.UserData;
using Pororoca.Domain.Features.Entities.GitHub;
using Pororoca.Domain.Features.Entities.Pororoca;
using Pororoca.Domain.Features.UpdateChecker;
using Pororoca.Infrastructure.Features.Requester;
using ReactiveUI;
using ReactiveUI.SourceGenerators;

namespace Pororoca.Desktop.ViewModels;

public sealed partial class MainWindowViewModel : ViewModelBase, ICollectionOrganizationItemParentViewModel
{
    #region COLLECTIONS ORGANIZATION

    public bool IsExpanded { get; set; }

    private volatile Task? loadUserCollectionsTask;

    [Reactive]
    public partial CollectionsGroupViewModel CollectionsGroupViewDataCtx { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> AddNewCollectionCmd { get; }
    public ReactiveCommand<RxVoid, RxVoid> ImportCollectionsFromFileCmd { get; }

    [Reactive]
    public partial bool IsTopRightLabelVisible { get; set; }

    [Reactive]
    public partial string TopRightLabelText { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SaveAllCmd { get; }

    // This property exists to cause an update on PVSHTextBlocks inside DataGrids
    // and ToolTips (URL, input file paths).
    // It's an int, but it could be anything.
    // DON'T REMOVE.
    [Reactive]
    public partial int EffectiveVariablesMayHaveChanged { get; set; } = 0;

    #endregion

    #region SCREENS

    public PageHolder<WelcomeViewModel> WelcomeView { get; }

    public PageHolder<CollectionViewModel> CollectionView { get; }

    public PageHolder<ExportCollectionViewModel> ExportCollectionView { get; }

    public PageHolder<CollectionVariablesViewModel> CollectionVariablesView { get; }

    public PageHolder<CollectionScopedAuthViewModel> CollectionScopedAuthView { get; }

    public PageHolder<CollectionScopedRequestHeadersViewModel> CollectionScopedRequestHeadersView { get; }

    public PageHolder<EnvironmentViewModel> EnvironmentView { get; }

    public PageHolder<ExportEnvironmentViewModel> ExportEnvironmentView { get; }

    public PageHolder<CollectionFolderViewModel> CollectionFolderView { get; }

    public PageHolder<HttpRequestViewModel> HttpRequestView { get; }

    public PageHolder<WebSocketConnectionViewModel> WebSocketConnectionView { get; }

    public PageHolder<WebSocketClientMessageViewModel> WebSocketClientMessageView { get; }

    public PageHolder<HttpRepeaterViewModel> HttpRepeaterView { get; }

    private readonly List<PageHolder> pages;

    #endregion

    #region LANGUAGE

    [Reactive]
    public partial bool IsLanguagePortuguese { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguagePortuguesCmd { get; }

    [Reactive]
    public partial bool IsLanguageEnglish { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageEnglishCmd { get; }

    [Reactive]
    public partial bool IsLanguageRussian { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageRussianCmd { get; }

    [Reactive]
    public partial bool IsLanguageItalian { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageItalianCmd { get; }

    [Reactive]
    public partial bool IsLanguageSimplifiedChinese { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageSimplifiedChineseCmd { get; }

    [Reactive]
    public partial bool IsLanguageGerman { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageGermanCmd { get; }

    [Reactive]
    public partial bool IsLanguageSpanish { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageSpanishCmd { get; }

    [Reactive]
    public partial bool IsLanguagePolish { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguagePolishCmd { get; }

    [Reactive]
    public partial bool IsLanguageThai { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageThaiCmd { get; }

    [Reactive]
    public partial bool IsLanguageTurkish { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageTurkishCmd { get; }

    [Reactive]
    public partial bool IsLanguageUkrainian { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageUkrainianCmd { get; }

    [Reactive]
    public partial bool IsLanguageMarathi { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SelectLanguageMarathiCmd { get; }


    #endregion

    #region THEMES

    [Reactive]
    public partial bool IsThemeLight { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToLightThemeCmd { get; }

    [Reactive]
    public partial bool IsThemeLight2 { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToLight2ThemeCmd { get; }

    [Reactive]
    public partial bool IsThemeDark { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToDarkThemeCmd { get; }

    [Reactive]
    public partial bool IsThemePampa { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToPampaThemeCmd { get; }

    [Reactive]
    public partial bool IsThemeAmazonianNight { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToAmazonianNightThemeCmd { get; }

    [Reactive]
    public partial bool IsThemeOcean { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToOceanThemeCmd { get; }

    [Reactive]
    public partial bool IsThemeBrazilwood { get; set; }
    public ReactiveCommand<RxVoid, RxVoid> SwitchToBrazilwoodThemeCmd { get; }

    #endregion

    #region GLOBAL OPTIONS

    public bool IsSslVerificationDisabled
    {
        get;
        set
        {
            this.RaiseAndSetIfChanged(ref field, value);
            PororocaRequester.Singleton.DisableSslVerification = value;
        }
    }

    public ReactiveCommand<RxVoid, RxVoid> ToggleSSLVerificationCmd { get; }

    #endregion

    #region USER PREFERENCES

    private UserPreferences? UserPrefs { get; set; }

    public bool AutoCheckForUpdatesEnabled
    {
        get;
        set
        {
            this.RaiseAndSetIfChanged(ref field, value);
            UserPrefs?.AutoCheckForUpdates = value;
        }
    }

    public ReactiveCommand<RxVoid, RxVoid> ToggleAutoCheckForUpdatesCmd { get; }

    #endregion

    #region UI TESTS

    [Reactive]
    public partial bool IsRunUITestsVisible { get; set; } =
#if DEBUG || UI_TESTS_ENABLED
        true;
#else
        false;
#endif

    public UITestsRunnerWindowViewModel UITestsVm => UITestsRunnerWindowViewModel.Instance;

    public ReactiveCommand<RxVoid, RxVoid> RunUITestsCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> StopUITestsCmd { get; }

    #endregion

    #region VERSION NAME

    [Reactive]
    public partial string VersionName { get; set; }

    #endregion

    #region WEBSITES

    private const string GitHubRepoUrl = "https://github.com/alexandrehtrb/Pororoca";
    private const string DocsWebSiteUrl = "https://pororoca.io/docs";
    private const string DonationsPageUrl = "https://github.com/alexandrehtrb/Pororoca/discussions/159";

    public ReactiveCommand<RxVoid, RxVoid> OpenDocsInWebBrowserCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> OpenGitHubRepoInWebBrowserCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> OpenDonationsPageInWebBrowserCmd { get; }

    #endregion

    public MainWindowViewModel()
    {
        #region COLLECTIONS ORGANIZATION
        CollectionsGroupViewDataCtx = new(this, SwitchVisiblePage);
        ImportCollectionsFromFileCmd = ReactiveCommand.CreateFromTask(ImportCollectionsAsync);
        AddNewCollectionCmd = ReactiveCommand.Create(AddNewCollection);
        IsTopRightLabelVisible = false;
        TopRightLabelText = string.Empty;
        SaveAllCmd = ReactiveCommand.CreateFromTask(SaveAllAsync);
        #endregion

        #region SCREENS
        this.pages = new();
        this.pages.Add(WelcomeView = new());
        this.pages.Add(CollectionView = new());
        this.pages.Add(ExportCollectionView = new());
        this.pages.Add(CollectionVariablesView = new());
        this.pages.Add(CollectionScopedAuthView = new());
        this.pages.Add(CollectionScopedRequestHeadersView = new());
        this.pages.Add(EnvironmentView = new());
        this.pages.Add(ExportEnvironmentView = new());
        this.pages.Add(CollectionFolderView = new());
        this.pages.Add(HttpRequestView = new());
        this.pages.Add(WebSocketConnectionView = new());
        this.pages.Add(WebSocketClientMessageView = new());
        this.pages.Add(HttpRepeaterView = new());
        #endregion

        #region LANGUAGE
        SelectLanguagePortuguesCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Portuguese));
        SelectLanguageEnglishCmd = ReactiveCommand.Create(() => SelectLanguage(Language.English));
        SelectLanguageRussianCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Russian));
        SelectLanguageItalianCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Italian));
        SelectLanguageSimplifiedChineseCmd = ReactiveCommand.Create(() => SelectLanguage(Language.SimplifiedChinese));
        SelectLanguageGermanCmd = ReactiveCommand.Create(() => SelectLanguage(Language.German));
        SelectLanguageSpanishCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Spanish));
        SelectLanguagePolishCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Polish));
        SelectLanguageThaiCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Thai));
        SelectLanguageTurkishCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Turkish));
        SelectLanguageUkrainianCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Ukrainian));
        SelectLanguageMarathiCmd = ReactiveCommand.Create(() => SelectLanguage(Language.Marathi));
        #endregion

        #region THEMES
        SwitchToLightThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Light));
        SwitchToLight2ThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Light2));
        SwitchToPampaThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Pampa));
        SwitchToDarkThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Dark));
        SwitchToAmazonianNightThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.AmazonianNight));
        SwitchToOceanThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Ocean));
        SwitchToBrazilwoodThemeCmd = ReactiveCommand.Create(() => SwitchToTheme(PororocaTheme.Brazilwood));
        UpdateMenuSelectedTheme();
        #endregion

        #region GLOBAL OPTIONS
        ToggleSSLVerificationCmd = ReactiveCommand.Create(ToggleSslVerification);
        #endregion

        #region USER DATA
        ToggleAutoCheckForUpdatesCmd = ReactiveCommand.Create(ToggleAutoCheckForUpdates);
        LoadUserData();
        ShowWelcomeIfNoCollectionsExist();
        #endregion

        #region UI TESTS
        RunUITestsCmd = ReactiveCommand.CreateFromTask(OpenUITestsDialogAsync);
        StopUITestsCmd = ReactiveCommand.Create(UITestsVm.StopTests);
        #endregion

        #region VERSION NAME
        VersionName = "v" + Assembly.GetExecutingAssembly().GetName().Version?.ToString(3);
        #endregion

        #region WEBSITES
        OpenDocsInWebBrowserCmd = ReactiveCommand.Create(() => OpenWebBrowser(DocsWebSiteUrl));
        OpenGitHubRepoInWebBrowserCmd = ReactiveCommand.Create(() => OpenWebBrowser(GitHubRepoUrl));
        OpenDonationsPageInWebBrowserCmd = ReactiveCommand.Create(() => OpenWebBrowser(DonationsPageUrl));
        #endregion
    }

    #region SCREENS

    public void SwitchVisiblePage(ViewModelBase? selectedItem)
    {
        if (selectedItem is EnvironmentsGroupViewModel)
        {
            return; // do nothing
        }

        var currentPage = this.pages.FirstOrDefault(p => p.Visible);
        var nextPage = this.pages.FirstOrDefault(p => p.PageType == selectedItem?.GetType());
        if (nextPage is not null)
        {
            nextPage.SetVM(selectedItem);
            if (currentPage is not null)
            {
                currentPage.Visible = false;

                // GAMBIARRA!!!
                // Se o usuário estiver saindo da tela de variáveis de coleção ou de ambiente, 
                // significa que talvez uma variável tenha mudado,
                // de modo que ela deva ficar colorida ou descolorida nos TextEditors e SyntaxHighlighterTextBoxes,
                // por exemplo, na URL, no corpo de requisição HTTP, mensagem de cliente WebSocket
                // ou dados de entrada de repetidora.
                // Isso também pode afetar as tooltips de URL e caminho de arquivos,
                // por isso EffectiveVariablesMayHaveChanged é incrementada (para forçar uma atualização).
                if (currentPage.PageType == typeof(CollectionVariablesViewModel)
                 || currentPage.PageType == typeof(EnvironmentViewModel))
                {
                    TextEditorConfiguration.InvalidateTextEditorsAreas();
                    SyntaxHighlightingTextPresenter.InvalidateSyntaxHighlighterTextBoxesTexts();
                    MainWindowVm.EffectiveVariablesMayHaveChanged++;
                }
            }
            nextPage.Visible = true;
        }
        else
        {
            this.pages.ForEach(p => p.Visible = false);
        }
    }

    private void ShowWelcomeIfNoCollectionsExist()
    {
        if (CollectionsGroupViewDataCtx.Items.Count == 0)
        {
            if (WelcomeView.VM is null)
            {
                WelcomeView.SetVM(WelcomeViewModel.Instance);
            }
            WelcomeView.Visible = true;
        }
    }

    #endregion

    #region COLLECTIONS ORGANIZATION

    public void MoveSubItemUp(CollectionOrganizationItemViewModel colItemVm) =>
        CollectionsGroupViewDataCtx.MoveSubItemUp(colItemVm);

    public void MoveSubItemDown(CollectionOrganizationItemViewModel colItemVm) =>
        CollectionsGroupViewDataCtx.MoveSubItemDown(colItemVm);

    public void AddNewCollection()
    {
        PororocaCollection newCol = new(Localizer.Instance.Collection.NewCollection);
        AddCollection(newCol, showItemInScreen: true);
    }

    internal void AddCollection(PororocaCollection col, bool showItemInScreen = false)
    {
        CollectionViewModel colVm = new(this, col);
        CollectionsGroupViewDataCtx.Items.Add(colVm);
        CollectionsGroupViewDataCtx.RefreshSubItemsAvailableMovements();
        if (showItemInScreen)
        {
            CollectionsGroupViewDataCtx.CollectionGroupSelectedItem = colVm;
        }
    }

    public void DuplicateCollection(CollectionViewModel colVm)
    {
        var collectionCopy = colVm.ToCollection().Copy(preserveIds: false);
        AddCollection(collectionCopy);
    }

    public void DeleteSubItem(CollectionOrganizationItemViewModel item)
    {
        CollectionsGroupViewDataCtx.Items.Remove((CollectionViewModel)item);
        CollectionsGroupViewDataCtx.RefreshSubItemsAvailableMovements();
        HideAllPages();
        ShowWelcomeIfNoCollectionsExist();
    }

    public void HideAllPages() =>
        this.pages.ForEach(p => p.Visible = false);

    public Task ImportCollectionsAsync() =>
        FileExporterImporter.ImportCollectionsAsync(this);

    private async Task SaveAllAsync()
    {
        if (CanSaveUserData())
        {
            SaveUserData();
            TopRightLabelText = Localizer.Instance.TopMenu.Saved;
            IsTopRightLabelVisible = true;
            await Task.Delay(3000);
            IsTopRightLabelVisible = false;
        }
    }

    #endregion

    #region LANGUAGE

    internal void SelectLanguage(Language lang)
    {
        Localizer.Instance.CurrentLanguage = lang;
        IsLanguagePortuguese = lang == Language.Portuguese;
        IsLanguageEnglish = lang == Language.English;
        IsLanguageRussian = lang == Language.Russian;
        IsLanguageItalian = lang == Language.Italian;
        IsLanguageSimplifiedChinese = lang == Language.SimplifiedChinese;
        IsLanguageGerman = lang == Language.German;
        IsLanguageSpanish = lang == Language.Spanish;
        IsLanguagePolish = lang == Language.Polish;
        IsLanguageThai = lang == Language.Thai;
        IsLanguageTurkish = lang == Language.Turkish;
        IsLanguageUkrainian = lang == Language.Ukrainian;
        IsLanguageMarathi = lang == Language.Marathi;
        foreach (var col in CollectionsGroupViewDataCtx.Items)
        {
            col.EnvironmentsGroupVm.UpdateSelectedEnvironmentName();
        }
    }

    #endregion

    #region THEMES

    private void SwitchToTheme(PororocaTheme theme)
    {
        PororocaThemeManager.CurrentTheme = theme;
        UpdateMenuSelectedTheme();
    }

    private void UpdateMenuSelectedTheme()
    {
        IsThemeLight = PororocaThemeManager.CurrentTheme == PororocaTheme.Light;
        IsThemeLight2 = PororocaThemeManager.CurrentTheme == PororocaTheme.Light2;
        IsThemeDark = PororocaThemeManager.CurrentTheme == PororocaTheme.Dark;
        IsThemePampa = PororocaThemeManager.CurrentTheme == PororocaTheme.Pampa;
        IsThemeAmazonianNight = PororocaThemeManager.CurrentTheme == PororocaTheme.AmazonianNight;
        IsThemeOcean = PororocaThemeManager.CurrentTheme == PororocaTheme.Ocean;
        IsThemeBrazilwood = PororocaThemeManager.CurrentTheme == PororocaTheme.Brazilwood;
    }

    #endregion

    #region GLOBAL OPTIONS

    private void ToggleSslVerification() =>
        IsSslVerificationDisabled = !IsSslVerificationDisabled;

    #endregion

    #region AUTO-CHECK FOR UPDATES

    private void ToggleAutoCheckForUpdates() =>
        AutoCheckForUpdatesEnabled = !AutoCheckForUpdatesEnabled;

    private void CheckForUpdates() =>
        Task.Run(() => UpdateAvailableChecker.CheckForUpdatesAsync(
            PororocaRequester.Singleton,
            Assembly.GetExecutingAssembly().GetName().Version!,
            (latestReleaseInfo) =>
            {
                Dispatcher.UIThread.Post(() => ShowUpdateReminder(latestReleaseInfo));
            }));

    #endregion

    #region USER DATA

    private static UserPreferences GetDefaultUserPrefs() =>
        new(Language.English, PororocaThemeManager.DefaultTheme, true, DateTime.Now);

    private void LoadUserData()
    {
        LoadUserPreferences();
        LoadUserCollections();
    }

    private void LoadUserPreferences()
    {
        // this needs to be before the migration dialog,
        // because here we load the localization strings
        UserPrefs = UserDataManager.LoadUserPreferences() ?? GetDefaultUserPrefs();
        SelectLanguage(UserPrefs.GetLanguage());

        // setting for userPrefs that don't have this flag
        AutoCheckForUpdatesEnabled = UserPrefs.AutoCheckForUpdates ?? true;

        if (UserPrefs.NeedsToCheckForUpdates())
        {
            UserPrefs!.SetLastUpdateCheckDateAsToday();
            CheckForUpdates();
        }
        else if (UserPrefs.HasLastUpdateCheckDate() == false)
        {
            UserPrefs.SetLastUpdateCheckDateAsToday();
        }

        if (UserPrefs.NeedsToAskForDonations())
        {
            UserPrefs!.SetLastAskedForDonationsDateAsToday();
            ShowAskForDonationsDialog();
        }
        else if (UserPrefs.HasLastAskedForDonationsDate() == false)
        {
            UserPrefs.SetLastAskedForDonationsDateAsToday();
        }

        if (UserDataManager.NeedsMacOSXUserDataFolderMigrationToV3())
        {
            // this is a silent migration.
            // users can manually delete the PororocaUserData_old folder afterwards.
            UserDataManager.ExecuteMacOSXUserDataFolderMigrationToV3();
            ShowMacOSXUserDataFolderMigratedV3Dialog();
        }
    }

    private void LoadUserCollections() =>
        this.loadUserCollectionsTask = Task.Run(async () =>
        {
            Dispatcher.UIThread.Invoke(() =>
            {
                TopRightLabelText = Localizer.Instance.TopMenu.Loading;
                IsTopRightLabelVisible = true;
            });
            await foreach (var col in UserDataManager.LoadUserCollectionsAsync())
            {
                // needs to be Invoke() instead of Post().
                // Invoke() -> immediate execution
                // Post() -> enqueue for future (but soon) execution
                Dispatcher.UIThread.Invoke(() => AddCollection(col));
            }
            await Task.Delay(500);
            Dispatcher.UIThread.Invoke(() => IsTopRightLabelVisible = false);
        });

    private bool CanSaveUserData() =>
        this.loadUserCollectionsTask != null && this.loadUserCollectionsTask.IsCompleted;

    public void SaveUserData()
    {
        // This means that the user data is still being loaded.
        if (CanSaveUserData() == false)
        {
            // IMPORTANT!
            // This protects against deleting all collections
            // if they were not loaded yet, in case the
            // startup takes a longer time.
            return;
        }

        UserPrefs!.SetLanguage(Localizer.Instance.CurrentLanguage);

        var cols = CollectionsGroupViewDataCtx
                                    .Items
                                    .Select(cvm => cvm.ToCollection())
                                    .DistinctBy(c => c.Id)
                                    .ToArray();

        UserPrefs!.Theme = PororocaThemeManager.CurrentTheme;

        UserDataManager.SaveUserData(UserPrefs, cols);
    }

    private void ShowUpdateReminder(GitHubGetReleaseResponse latestVersionInfo) =>
        Dialogs.ShowDialog(
            title: Localizer.Instance.UpdateReminder.DialogTitle,
            message: string.Format(Localizer.Instance.UpdateReminder.DialogMessage, latestVersionInfo.Description),
            buttons: ButtonEnum.OkCancel,
            onButtonOkClicked: () => OpenWebBrowser(latestVersionInfo.HtmlUrl));

    private void ShowMacOSXUserDataFolderMigratedV3Dialog()
    {
        string newUserDataDirPath = UserDataManager.GetUserDataFolder().FullName;
        string message = string.Format(Localizer.Instance.MacOSXUserDataFolderMigratedV3Dialog.Message, newUserDataDirPath);

        Dialogs.ShowDialog(
            title: Localizer.Instance.MacOSXUserDataFolderMigratedV3Dialog.Title,
            message: message,
            buttons: ButtonEnum.Ok);
    }

    private void ShowAskForDonationsDialog() =>
        Dialogs.ShowDialog(
            title: Localizer.Instance.DonationsDialog.Title,
            message: Localizer.Instance.DonationsDialog.Message,
            buttons: ButtonEnum.OkCancel,
            onButtonOkClicked: () => OpenWebBrowser(DonationsPageUrl));

    private static void OpenWebBrowser(string url)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            else if (OperatingSystem.IsLinux())
            {
                Process.Start("xdg-open", url);
            }
            else if (OperatingSystem.IsMacOS())
            {
                Process.Start("open", url);
            }
        }
        catch (Exception)
        {
            // Process.Start can throw several errors (not all of them documented),
            // just ignore all of them.
        }
    }

    #endregion

    #region UI TESTS

#if DEBUG || UI_TESTS_ENABLED
    private Task OpenUITestsDialogAsync()
    {
        Pororoca.Desktop.Views.UITestsRunnerWindow uiTestsRunnerWindow = new();
        uiTestsRunnerWindow.Show(Pororoca.Desktop.Views.MainWindow.Instance!);
        return Task.CompletedTask;
    }

    private void StopUITests() => UITestsRunnerWindowViewModel.Instance.StopTests();

#else
    private Task OpenUITestsDialogAsync() => Task.CompletedTask;
#endif

    #endregion
}