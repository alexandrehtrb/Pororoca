using System.Collections.ObjectModel;
using System.Net;
using ReactiveUI.Primitives;
using System.Security.Authentication;
using System.Threading.Channels;
using AvaloniaEdit.Document;
using MsBox.Avalonia.Enums;
using Pororoca.Desktop.Controls;
using Pororoca.Desktop.Converters;
using Pororoca.Desktop.ExportImport;
using Pororoca.Desktop.HotKeys;
using Pororoca.Desktop.Localization;
using Pororoca.Desktop.ViewModels.DataGrids;
using Pororoca.Domain.Features.Common;
using Pororoca.Domain.Features.Entities.Pororoca;
using Pororoca.Domain.Features.Entities.Pororoca.WebSockets;
using Pororoca.Domain.Features.Requester;
using Pororoca.Domain.Features.TranslateRequest;
using Pororoca.Domain.Features.VariableResolution;
using Pororoca.Infrastructure.Features.Requester;
using Pororoca.Infrastructure.Features.WebSockets;
using ReactiveUI;
using ReactiveUI.SourceGenerators;
using static Pororoca.Desktop.Localization.TimeTextFormatter;
using static Pororoca.Domain.Features.Common.AvailablePororocaRequestSelectionOptions;
using static Pororoca.Domain.Features.Common.HttpStatusCodeFormatter;
using static Pororoca.Domain.Features.Common.HttpVersionFormatter;
using static Pororoca.Domain.Features.TranslateRequest.WebSockets.ClientMessage.PororocaWebSocketClientMessageTranslator;
using static Pororoca.Domain.Features.TranslateRequest.WebSockets.ClientMessage.PororocaWebSocketClientMessageValidator;
using static Pororoca.Domain.Features.TranslateRequest.WebSockets.Connection.PororocaWebSocketConnectionTranslator;
using static Pororoca.Domain.Features.TranslateRequest.WebSockets.Connection.PororocaWebSocketConnectionValidator;
using System.Net.WebSockets;

namespace Pororoca.Desktop.ViewModels;

public sealed partial class WebSocketConnectionViewModel : CollectionOrganizationItemParentViewModel<WebSocketClientMessageViewModel>
{
    #region COLLECTION ORGANIZATION

    internal PororocaVariableSyntaxHighlightingDefinitionSet PororocaVarSyntaxHighlightingDefinitionSet { get; }

    public ReactiveCommand<RxVoid, RxVoid> AddNewWebSocketClientMessageCmd { get; }

    #endregion

    #region CONNECTION

    internal CollectionViewModel Collection { get; }
    private readonly IPororocaHttpClientProvider httpClientProvider;
    private readonly WebSocketClientSideConnector connector;

    [Reactive]
    public partial string ConnectDisconnectCancelButtonText { get; set; }

    [Reactive]
    public partial string ConnectDisconnectCancelButtonToolTip { get; set; }

    private WebSocketConnectionState connectionStateField;
    public WebSocketConnectionState ConnectionState
    {
        // At the beginning, this.connectionStateField will be 0,
        // which corresponds to Disconnected in the enum.
        get => this.connectionStateField;
        set
        {
            NameEditableVm.Icon = value switch
            {
                WebSocketConnectionState.Connected or
                WebSocketConnectionState.Disconnecting => EditableTextBlockIcon.ConnectedWebSocket,
                _ => EditableTextBlockIcon.DisconnectedWebSocket
            };
            IsConnected = value switch
            {
                WebSocketConnectionState.Connected or
                WebSocketConnectionState.Disconnecting => true,
                _ => false
            };
            IsConnectingOrDisconnecting = value switch
            {
                WebSocketConnectionState.Connecting or
                WebSocketConnectionState.Disconnecting => true,
                _ => false
            };
            ConnectDisconnectCancelButtonText = value switch
            {
                WebSocketConnectionState.Disconnected => Localizer.Instance.WebSocketConnection.Connect,
                WebSocketConnectionState.Connecting => Localizer.Instance.WebSocketConnection.CancelConnect,
                WebSocketConnectionState.Connected => Localizer.Instance.WebSocketConnection.Disconnect,
                WebSocketConnectionState.Disconnecting => Localizer.Instance.WebSocketConnection.CancelDisconnect,
                _ => string.Empty
            };
            ConnectDisconnectCancelButtonToolTip = value switch
            {
                WebSocketConnectionState.Disconnected => Localizer.Instance.WebSocketConnection.ConnectToolTip,
                WebSocketConnectionState.Connecting => Localizer.Instance.WebSocketConnection.CancelConnectToolTip,
                WebSocketConnectionState.Connected => Localizer.Instance.WebSocketConnection.DisconnectToolTip,
                WebSocketConnectionState.Disconnecting => Localizer.Instance.WebSocketConnection.CancelDisconnect,
                _ => string.Empty
            };
            this.connectionStateField = value;
        }
    }

    [Reactive]
    public partial bool IsConnected { get; set; }

    [Reactive]
    public partial bool IsConnectingOrDisconnecting { get; set; }

    [Reactive]
    public partial bool IsDisableTlsVerificationVisible { get; set; }

    private CancellationTokenSource? cancelConnectionAttemptTokenSource;

    private CancellationTokenSource? cancelDisconnectionAttemptTokenSource;

    public ReactiveCommand<RxVoid, RxVoid> DisableTlsVerificationCmd { get; }

    // To preserve the state of the last shown request tab

    [Reactive]
    public partial int SelectedConnectionTabIndex { get; set; }

    private string urlField;
    public string Url
    {
        get => this.urlField;
        set
        {
            this.RaiseAndSetIfChanged(ref this.urlField, value);
            // clear invalid warnings if user starts typing to fix them
            if (HasUrlValidationProblem)
                ClearInvalidConnectionWarnings();
        }
    }

    [Reactive]
    public partial bool HasUrlValidationProblem { get; set; }

    public override ObservableCollection<WebSocketClientMessageViewModel> Items { get; } = new();

    #endregion

    #region CONNECTION REQUEST HTTP VERSION

    public ObservableCollection<string> HttpVersionSelectionOptions { get; }

    public int HttpVersionSelectedIndex
    {
        get;
        set
        {
            this.RaiseAndSetIfChanged(ref field, value);
            // clear invalid warnings if user starts typing to fix them
            if (HasHttpVersionValidationProblem)
                ClearInvalidConnectionWarnings();
        }
    }

    [Reactive]
    public partial bool HasHttpVersionValidationProblem { get; set; }

    private decimal HttpVersion =>
        AvailableHttpVersionsForWebSockets[HttpVersionSelectedIndex];

    #endregion

    #region REQUEST VALIDATION MESSAGE

    private string? invalidConnectionErrorCodeField;
    private string? InvalidConnectionErrorCode
    {
        get => this.invalidConnectionErrorCodeField;
        set
        {
            this.invalidConnectionErrorCodeField = value;
            IsInvalidConnectionErrorVisible = value is not null;
            InvalidConnectionError = value switch
            {
                TranslateRequestErrors.WindowsAuthLoginCannotBeBlank => Localizer.Instance.RequestValidation.WindowsAuthLoginCannotBeBlank,
                TranslateRequestErrors.WindowsAuthPasswordCannotBeBlank => Localizer.Instance.RequestValidation.WindowsAuthPasswordCannotBeBlank,
                TranslateRequestErrors.WindowsAuthDomainCannotBeBlank => Localizer.Instance.RequestValidation.WindowsAuthDomainCannotBeBlank,
                TranslateRequestErrors.ClientCertificatePkcs12CertificateFileNotFound => Localizer.Instance.RequestValidation.ClientCertificateFileNotFound,
                TranslateRequestErrors.ClientCertificatePemCertificateFileNotFound => Localizer.Instance.RequestValidation.ClientCertificateFileNotFound,
                TranslateRequestErrors.ClientCertificatePkcs12PasswordCannotBeBlank => Localizer.Instance.RequestValidation.ClientCertificatePkcs12PasswordCannotBeBlank,
                TranslateRequestErrors.ClientCertificatePemPrivateKeyFileNotFound => Localizer.Instance.RequestValidation.ClientCertificatePemPrivateKeyFileNotFound,
                TranslateRequestErrors.InvalidUrl => Localizer.Instance.RequestValidation.InvalidUrl,
                TranslateRequestErrors.Http2UnavailableInOSVersion => Localizer.Instance.RequestValidation.Http2Unavailable,
                TranslateRequestErrors.WebSocketHttpVersionUnavailable => Localizer.Instance.RequestValidation.WebSocketHttpVersionUnavailable,
                TranslateRequestErrors.WebSocketCompressionMaxWindowBitsOutOfRange => Localizer.Instance.RequestValidation.WebSocketCompressionMaxWindowBitsOutOfRange,
                TranslateRequestErrors.WebSocketKeepAliveIntervalLowerThanZero => Localizer.Instance.RequestValidation.WebSocketKeepAliveIntervalLowerThanZero,
                TranslateRequestErrors.WebSocketKeepAliveTimeoutLowerThanZero => Localizer.Instance.RequestValidation.WebSocketKeepAliveTimeoutLowerThanZero,
                TranslateRequestErrors.WebSocketUnknownConnectionTranslationError => Localizer.Instance.RequestValidation.WebSocketUnknownConnectionTranslationError,
                _ => Localizer.Instance.RequestValidation.WebSocketUnknownConnectionTranslationError
            };
            HasUrlValidationProblem = (value == TranslateRequestErrors.InvalidUrl);
            HasHttpVersionValidationProblem = (value == TranslateRequestErrors.Http2UnavailableInOSVersion);

            // do not colourize errors and switch tab if problem is in collection-scoped auth
            if (RequestAuthDataCtx.AuthMode == PororocaRequestAuthMode.InheritFromCollection)
                return;

            RequestAuthDataCtx.HighlightValidationProblems(value);

            if (RequestAuthDataCtx.HasValidationProblem)
            {
                // TODO: Improve this, do not use fixed values to resolve index
                SelectedConnectionTabIndex = 1;
            }
        }
    }

    [Reactive]
    public partial bool IsInvalidConnectionErrorVisible { get; set; }
    [Reactive]
    public partial string? InvalidConnectionError { get; set; }

    #endregion

    #region CONNECTION OPTIONS

    [Reactive]
    public partial int ConnectionOptionSelectedIndex { get; set; }

    #region CONNECTION OPTION HEADERS

    public RequestHeadersDataGridViewModel RequestHeadersTableVm { get; }

    #endregion

    #region CONNECTION OPTION SUBPROTOCOLS

    public KeyValueParamsDataGridViewModel SubprotocolsTableVm { get; }

    #endregion

    #region CONNECTION OPTION COMPRESSION

    [Reactive]
    public partial bool EnableCompression { get; set; }

    [Reactive]
    public partial bool CompressionClientContextTakeoverEnabled { get; set; }

    [Reactive]
    public partial int CompressionClientMaxWindowBits { get; set; }

    [Reactive]
    public partial bool CompressionServerContextTakeoverEnabled { get; set; }

    [Reactive]
    public partial int CompressionServerMaxWindowBits { get; set; }

    #endregion

    #region CONNECTION OPTION KEEP ALIVE

    [Reactive]
    public partial int KeepAliveIntervalInSeconds { get; set; }

    [Reactive]
    public partial int KeepAliveTimeoutInSeconds { get; set; }

    #endregion

    #endregion

    #region CONNECTION REQUEST AUTH

    [Reactive]
    public partial RequestAuthViewModel RequestAuthDataCtx { get; set; }

    #endregion

    #region CONNECTION RESPONSE

    [Reactive]
    public partial bool WasConnectionSuccessful { get; private set; }

    [Reactive]
    public partial string? ConnectionExceptionContent { get; set; }

    [Reactive]
    public partial string? ResponseStatusCodeElapsedTimeTitle { get; private set; }

    public KeyValueParamsDataGridViewModel ConnectionResponseHeadersTableVm { get; }

    #endregion

    #region EXCHANGED MESSAGES

    private string? InvalidClientMessageErrorCode
    {
        get;
        set
        {
            field = value;
            IsInvalidClientMessageErrorVisible = value is not null;
            InvalidClientMessageError = value switch
            {
                TranslateRequestErrors.WebSocketNotConnected => Localizer.Instance.RequestValidation.WebSocketNotConnected,
                TranslateRequestErrors.WebSocketClientMessageContentFileNotFound => Localizer.Instance.RequestValidation.WebSocketClientMessageContentFileNotFound,
                TranslateRequestErrors.WebSocketUnknownClientMessageTranslationError => Localizer.Instance.RequestValidation.WebSocketUnknownClientMessageTranslationError,
                _ => Localizer.Instance.RequestValidation.WebSocketUnknownClientMessageTranslationError
            };
        }
    }

    [Reactive]
    public partial bool IsInvalidClientMessageErrorVisible { get; set; }
    [Reactive]
    public partial string? InvalidClientMessageError { get; set; }

    [Reactive]
    public partial bool IsSendingAMessage { get; set; }

    public ObservableCollection<WebSocketExchangedMessageViewModel> ExchangedMessages { get; }

    [Reactive]
    public partial int MessageToSendSelectedIndex { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SendMessageCmd { get; }

    #endregion

    #region MESSAGE DETAIL

    [Reactive]
    public partial string? SelectedExchangedMessageType { get; set; }

    [Reactive]
    public partial TextDocument? SelectedExchangedMessageContentTextDocument { get; set; }

    public string? SelectedExchangedMessageContent
    {
        get => SelectedExchangedMessageContentTextDocument?.Text;
        set => SelectedExchangedMessageContentTextDocument = new(value ?? string.Empty);
    }

    public WebSocketExchangedMessageViewModel? SelectedExchangedMessage
    {
        get;
        set
        {
            this.RaiseAndSetIfChanged(ref field, value);
            OnSelectedExchangedMessageChanged(value);
        }
    }

    public bool IsSelectedExchangedMessageContentJson { get; set; }

    [Reactive]
    public partial bool IsSaveSelectedExchangedMessageToFileVisible { get; set; }

    [Reactive]
    public partial bool IsSaveAllExchangedMessagesToFilesVisible { get; set; }

    public ReactiveCommand<RxVoid, RxVoid> SaveSelectedExchangedMessageToFileCmd { get; }

    public ReactiveCommand<RxVoid, RxVoid> SaveAllExchangedMessagesToFilesCmd { get; }

    #endregion

    public WebSocketConnectionViewModel(ICollectionOrganizationItemParentViewModel parentVm,
                                        CollectionViewModel col,
                                        PororocaWebSocketConnection ws) : base(parentVm, ws.Name)
    {
        #region COLLECTION ORGANIZATION
        Localizer.Instance.SubscribeToLanguageChange(OnLanguageChanged);

        NameEditableVm!.Icon = EditableTextBlockIcon.DisconnectedWebSocket;
        AddNewWebSocketClientMessageCmd = ReactiveCommand.Create(AddNewWebSocketClientMessage);
        Collection = col;
        PororocaVarSyntaxHighlightingDefinitionSet = Collection.PororocaVarSyntaxHighlightingDefinitionSet;
        #endregion

        #region CONNECTION

        this.httpClientProvider = PororocaHttpClientProvider.Singleton;
        this.connector = new(collectOnlyServerSideMessages: false, bufferSize: 65_536);
        this.connector.OnConnectionChanged = OnWebSocketConnectionChanged;

        if (ws.ClientMessages is not null)
        {
            foreach (var wsReqMsg in ws.ClientMessages)
                Items.Add(new(this, wsReqMsg));

            RefreshSubItemsAvailableMovements();
        }

        ConnectDisconnectCancelButtonText = Localizer.Instance.WebSocketConnection.Connect;
        ConnectDisconnectCancelButtonToolTip = Localizer.Instance.WebSocketConnection.ConnectToolTip;
        DisableTlsVerificationCmd = ReactiveCommand.Create(DisableTlsVerification);

        #endregion

        #region CONNECTION REQUEST HTTP VERSION AND URL
        this.urlField = ws.Url;

        HttpVersionSelectionOptions = new(AvailableHttpVersionsForWebSockets.Select(FormatHttpVersion));
        int httpVersionSelectionIndex = HttpVersionSelectionOptions.IndexOf(FormatHttpVersion(ws.HttpVersion));
        HttpVersionSelectedIndex = httpVersionSelectionIndex >= 0 ? httpVersionSelectionIndex : 0;
        #endregion

        #region CONNECTION REQUEST AUTH
        RequestAuthDataCtx = new(col, ws.CustomAuth, true, ClearInvalidConnectionWarnings);
        #endregion

        #region CONNECTION OPTIONS

        ConnectionOptionSelectedIndex = 0;

        #region CONNECTION OPTION HEADERS

        RequestHeadersTableVm = new(Collection, ws.Headers);

        #endregion

        #region CONNECTION OPTION SUBPROTOCOLS

        SubprotocolsTableVm = new(ws.Subprotocols);

        #endregion

        #region CONNECTION OPTION COMPRESSION

        if (ws.EnableCompression)
        {
            EnableCompression = true;
            CompressionClientContextTakeoverEnabled = ws.CompressionOptions!.ClientContextTakeover;
            CompressionClientMaxWindowBits = ws.CompressionOptions!.ClientMaxWindowBits;
            CompressionServerContextTakeoverEnabled = ws.CompressionOptions!.ServerContextTakeover;
            CompressionServerMaxWindowBits = ws.CompressionOptions!.ServerMaxWindowBits;
        }
        else
        {
            EnableCompression = false;
            CompressionClientContextTakeoverEnabled = PororocaWebSocketCompressionOptions.DefaultClientContextTakeover;
            CompressionClientMaxWindowBits = PororocaWebSocketCompressionOptions.DefaultClientMaxWindowBits;
            CompressionServerContextTakeoverEnabled = PororocaWebSocketCompressionOptions.DefaultServerContextTakeover;
            CompressionServerMaxWindowBits = PororocaWebSocketCompressionOptions.DefaultServerMaxWindowBits;
        }

        #endregion

        #region CONNECTION OPTION KEEP ALIVE

        KeepAliveIntervalInSeconds = ws.KeepAlive?.IntervalInSeconds ?? PororocaWebSocketKeepAlive.DefaultIntervalInSeconds;
        KeepAliveTimeoutInSeconds = ws.KeepAlive?.TimeoutInSeconds ?? 0;

        #endregion

        #endregion

        #region EXCHANGED MESSAGES
        ConnectionResponseHeadersTableVm = new(new List<PororocaKeyValueParam>());
        ExchangedMessages = new();
        SendMessageCmd = ReactiveCommand.CreateFromTask(SendMessageAsync);
        #endregion

        #region MESSAGE DETAIL
        // we need to always set SelectedExchangedMessageContent with a value, even if it is null,
        // to initialize with a TextDocument object
        SelectedExchangedMessageContent = null;
        SaveSelectedExchangedMessageToFileCmd = ReactiveCommand.CreateFromTask(SaveSelectedExchangedMessageToFileAsync);
        SaveAllExchangedMessagesToFilesCmd = ReactiveCommand.CreateFromTask(SaveAllExchangedMessagesToFilesAsync);
        #endregion
    }

    #region COLLECTION ORGANIZATION

    public override void PasteToThis()
    {
        var itemsToPaste = ClipboardArea.Instance.FetchCopiesOfWebSocketClientMessages();
        foreach (var itemToPaste in itemsToPaste)
        {
            AddWebSocketClientMessage(itemToPaste);
        }
    }

    private void AddNewWebSocketClientMessage()
    {
        PororocaWebSocketClientMessage wsReqMsg = new(PororocaWebSocketMessageType.Text,
                                                      Localizer.Instance.WebSocketClientMessage.NewMessage);
        AddWebSocketClientMessage(wsReqMsg, showItemInScreen: true);
    }

    public void AddWebSocketClientMessage(PororocaWebSocketClientMessage wsReqMsgToAdd, bool showItemInScreen = false)
    {
        WebSocketClientMessageViewModel wsReqMsgToAddVm = new(this, wsReqMsgToAdd);

        Items.Add(wsReqMsgToAddVm);
        IsExpanded = true;
        RefreshSubItemsAvailableMovements();
        SetAsItemInFocus(wsReqMsgToAddVm, showItemInScreen);
    }

    private void OnLanguageChanged()
    {
        if (InvalidConnectionErrorCode is not null)
        {
            string code = InvalidConnectionErrorCode;
            InvalidConnectionErrorCode = code; // this will trigger an update
        }

        if (InvalidClientMessageErrorCode is not null)
        {
            string code = InvalidClientMessageErrorCode;
            InvalidClientMessageErrorCode = code; // this will trigger an update
        }

        // this will trigger an update on the connect/disconnect/cancel ws button texts
        var state = this.connectionStateField;
        ConnectionState = state;
    }

    #endregion

    #region REQUEST HTTP METHOD, HTTP VERSION AND URL

    #endregion

    #region CONNECTION REQUEST HEADERS

    #endregion

    #region CONNECTION OPTION SUBPROTOCOLS

    #endregion

    #region CONVERT VIEW INPUTS TO REQUEST ENTITY

    private PororocaWebSocketCompressionOptions? WrapCompressionOptionsFromInputs() =>
        EnableCompression ?
            new(CompressionClientMaxWindowBits,
                CompressionClientContextTakeoverEnabled,
                CompressionServerMaxWindowBits,
                CompressionServerContextTakeoverEnabled) :
            null;

    public PororocaWebSocketConnection ToWebSocketConnection() => new(
        Name: Name,
        HttpVersion: HttpVersion,
        Url: Url,
        CustomAuth: RequestAuthDataCtx.ToCustomAuth(),
        Headers: RequestHeadersTableVm.Items.Count == 0 ? null : RequestHeadersTableVm.ConvertItemsToDomain(),
        ClientMessages: Items.Count == 0 ? null : Items.Select(i => i.ToWebSocketClientMessage()).ToList(),
        Subprotocols: SubprotocolsTableVm.Items.Count == 0 ? null : SubprotocolsTableVm.ConvertItemsToDomain(),
        CompressionOptions: WrapCompressionOptionsFromInputs(),
        KeepAlive: (KeepAliveIntervalInSeconds != PororocaWebSocketKeepAlive.DefaultIntervalInSeconds || KeepAliveTimeoutInSeconds > 0) ? new(KeepAliveIntervalInSeconds, KeepAliveTimeoutInSeconds) : null);

    #endregion

    #region CONNECT / DISCONNECT

    private void ClearInvalidConnectionWarnings()
    {
        this.invalidConnectionErrorCodeField = null;
        IsInvalidConnectionErrorVisible = false;
        InvalidConnectionError = null;

        HasUrlValidationProblem = false;
        HasHttpVersionValidationProblem = false;

        RequestAuthDataCtx.ClearRequestAuthValidationWarnings();
    }

    private void OnWebSocketConnectionChanged(WebSocketConnectionState state, Exception? ex)
    {
        ConnectionState = state;
        ConnectionExceptionContent = ex?.ToString();
        if (state == WebSocketConnectionState.Connected || ex is not null)
        {
            // TODO: do not use fixed integers here, find a better way
            SelectedConnectionTabIndex = 2;
        }
        IsDisableTlsVerificationVisible = IsInvalidTlsCertificateWsException(ex);
    }

    private static bool IsInvalidTlsCertificateWsException(Exception? ex) =>
        ex?.InnerException?.InnerException is AuthenticationException aex
     && aex.Message.Contains("remote certificate is invalid", StringComparison.InvariantCultureIgnoreCase);

    public Task ConnectDisconnectCancelAsync()
    {
        switch (ConnectionState)
        {
            case WebSocketConnectionState.Disconnected:
                return ConnectAsync();
            case WebSocketConnectionState.Connecting:
                CancelConnect();
                return Task.CompletedTask;
            case WebSocketConnectionState.Connected:
                return DisconnectAsync();
            case WebSocketConnectionState.Disconnecting:
                CancelDisconnect();
                return Task.CompletedTask;
            default:
                return Task.CompletedTask;
        }
    }

    public async Task ConnectAsync()
    {
        var wsConn = ToWebSocketConnection();
        var effectiveVars = ((IPororocaVariableResolver)Collection).GetEffectiveVariables();
        bool disableTlsVerification = MainWindowVm.IsSslVerificationDisabled;

        if (!IsValidConnection(effectiveVars, Collection.CollectionScopedAuth, wsConn, out var resolvedUri, out string? translateUriErrorCode))
        {
            InvalidConnectionErrorCode = translateUriErrorCode;
        }
        else if (!TryTranslateConnection(effectiveVars, Collection.CollectionScopedAuth, Collection.CollectionScopedRequestHeaders, this.httpClientProvider, wsConn, disableTlsVerification,
                                         out var resolvedClients, out string? translateConnErrorCode))
        {
            InvalidConnectionErrorCode = translateConnErrorCode;
        }
        else
        {
            InvalidConnectionErrorCode = null;
            ExchangedMessages.Clear();
            IsSaveAllExchangedMessagesToFilesVisible = false;
            this.cancelConnectionAttemptTokenSource = new();
            // This needs to be done in a different thread.
            // Awaiting the request.RequestAsync() here, or simply returning its Task,
            // causes the UI to freeze for a few seconds, especially when performing the first request to a server.
            // That is why we are invoking the code to run in a new thread, like below.
            await Task.Yield();
            await this.connector.ConnectAsync(resolvedClients.wsCli!, resolvedClients.httpCli!, resolvedUri!, this.cancelConnectionAttemptTokenSource.Token);
            WasConnectionSuccessful = this.connector.ConnectionException is null;
            ResponseStatusCodeElapsedTimeTitle = FormatResponseTitle(this.connector.ElapsedConnectionTimeSpan, resolvedClients.wsCli!.HttpStatusCode);
            ConnectionResponseHeadersTableVm.Items.Clear();
            var resHeaders = this.connector.ConnectionHttpHeaders?.SelectMany(
                kv => kv.Value.Select(val => new KeyValueParamViewModel(ConnectionResponseHeadersTableVm.Items, true, kv.Key, val))).ToList()
                ?? new List<KeyValueParamViewModel>();
            foreach (var header in resHeaders)
            {
                ConnectionResponseHeadersTableVm.Items.Add(header);
            }
            if (WasConnectionSuccessful)
            {
                await CollectExchangedMessagesAsync(this.connector.ExchangedMessagesCollector!);
            }
        }
    }

    public void CancelConnect() =>
        this.cancelConnectionAttemptTokenSource?.Cancel();

    public Task DisconnectAsync()
    {
        this.cancelDisconnectionAttemptTokenSource = new();
        // This needs to be done in a different thread.
        // Awaiting the request.RequestAsync() here, or simply returning its Task,
        // causes the UI to freeze for a few seconds, especially when performing the first request to a server.
        // That is why we are invoking the code to run in a new thread, like below.
        return Task.Run(() => this.connector.DisconnectAsync(this.cancelDisconnectionAttemptTokenSource.Token));
    }

    private void CancelDisconnect() =>
        this.cancelDisconnectionAttemptTokenSource?.Cancel();

    private void DisableTlsVerification()
    {
        MainWindowVm.IsSslVerificationDisabled = true;
        IsDisableTlsVerificationVisible = false;
    }

    private static string FormatResponseTitle(TimeSpan elapsedTime, HttpStatusCode statusCode) =>
        string.Format("{0} ({1})",
            FormatHttpStatusCodeText(statusCode),
            FormatTimeText(elapsedTime));

    #endregion

    #region EXCHANGED MESSAGES

    private async Task SendMessageAsync()
    {
        if (ConnectionState != WebSocketConnectionState.Connected)
        {
            InvalidClientMessageErrorCode = TranslateRequestErrors.WebSocketNotConnected;
        }
        else
        {
            var msg = Items[MessageToSendSelectedIndex].ToWebSocketClientMessage();
            var effectiveVars = ((IPororocaVariableResolver)Collection).GetEffectiveVariables();
            if (!IsValidClientMessage(effectiveVars, msg, out string? validationErrorCode))
            {
                InvalidClientMessageErrorCode = validationErrorCode;
            }
            else if (!TryTranslateClientMessage(effectiveVars, msg, out byte[]? resolvedMsgBytes, out FileStream? resolvedStreamToSend, out string? translationErrorCode))
            {
                InvalidClientMessageErrorCode = translationErrorCode;
            }
            else
            {
                InvalidClientMessageErrorCode = null;

                if (resolvedMsgBytes is not null)
                {
                    await this.connector.SendMessageAsync(msg.MessageType.ToWebSocketMessageType(), resolvedMsgBytes, msg.DisableCompressionForThis);
                }
                else if (resolvedStreamToSend is not null)
                {
                    await this.connector.SendMessageAsync(msg.MessageType.ToWebSocketMessageType(), resolvedStreamToSend, msg.DisableCompressionForThis);
                }
            }
        }
    }

    private async Task CollectExchangedMessagesAsync(ChannelReader<WebSocketMessage> channelReader)
    {
        await foreach (var msg in channelReader.ReadAllAsync())
        {
            var vm = new WebSocketExchangedMessageViewModel(msg, DateTimeOffset.Now);
            ExchangedMessages.Insert(0, vm);
            IsSaveAllExchangedMessagesToFilesVisible = ExchangedMessages.Any(msg => msg.CanBeSavedToFile);
        }
    }

    #endregion

    #region MESSAGE DETAIL

    private void OnSelectedExchangedMessageChanged(WebSocketExchangedMessageViewModel? vm)
    {
        SelectedExchangedMessageType = vm?.TypeDescription;
        SelectedExchangedMessageContent = vm?.TextContent;
        IsSaveSelectedExchangedMessageToFileVisible = vm?.CanBeSavedToFile ?? false;
    }

    public Task SaveSelectedExchangedMessageToFileAsync()
    {
        if (SelectedExchangedMessage is not null && SelectedExchangedMessage.CanBeSavedToFile)
        {
            return SaveExchangedMessageToFileAsync(SelectedExchangedMessage);
        }
        else
        {
            return Task.CompletedTask;
        }
    }

    private static string GenerateDefaultInitialFileName(string wsName, int index, WebSocketExchangedMessageViewModel vm)
    {
        string fileExtensionWithoutDot = vm.IsJsonTextContent ? "json" : "txt";
        string from = vm.IsFromClient ? "fromClient" : "fromServer";
        return $"ws-{wsName}-msg{index}-{from}-{vm.ShortInstantDescription}.{fileExtensionWithoutDot}";
    }

    private async Task SaveExchangedMessageToFileAsync(WebSocketExchangedMessageViewModel exchangedMessage)
    {
        // WARNING: WebSocket messages that came from the client
        // and are file-based cannot be saved.
        int index = ExchangedMessages.Contains(exchangedMessage) ?
                    ExchangedMessages.Count - ExchangedMessages.IndexOf(exchangedMessage) :
                    0;
        string initialFileName = GenerateDefaultInitialFileName(Name, index, exchangedMessage);

        string? saveFileOutputPath = await FileExporterImporter.SelectPathForFileToBeSavedAsync(initialFileName);
        if (saveFileOutputPath != null)
        {
            // We must use File.Create() instead of File.OpenWrite(),
            // to truncate the file first and then write on it.
            using FileStream fs = File.Create(saveFileOutputPath);
            await fs.WriteAsync((Memory<byte>)exchangedMessage.Bytes!);
        }
    }

    private async Task SaveAllExchangedMessagesToFilesAsync()
    {
        if (!ExchangedMessages.Any())
            return;

        string? destinationFolderPath = await FileExporterImporter.SelectFolderAsync();
        if (destinationFolderPath is null)
            return;

        try
        {
            for (int i = 0; i < ExchangedMessages.Count; i++)
            {
                // last msgs are the most recent; order is reversed.
                var vm = ExchangedMessages[ExchangedMessages.Count - 1 - i];
                if (!vm.CanBeSavedToFile)
                    continue;

                string fileName = GenerateDefaultInitialFileName(Name, i+1, vm);
                string filePath = Path.Combine(destinationFolderPath, fileName);
                using FileStream fs = File.Create(filePath);
                await fs.WriteAsync((Memory<byte>)vm.Bytes!);
            }
        }
        catch (Exception ex)
        {
            PororocaLogger.Instance?.Log(PororocaLogLevel.Warning, "Failed to save WebSocket messages to files.", ex);
            Dialogs.ShowDialog(
                title: Localizer.Instance.WebSocketExchangedMessages.CouldNotSaveAllToFilesDialogTitle,
                message: Localizer.Instance.WebSocketExchangedMessages.CouldNotSaveAllToFilesDialogMessage,
                buttons: ButtonEnum.Ok,
                onButtonOkClicked: () => { });
        }
    }

    #endregion
}