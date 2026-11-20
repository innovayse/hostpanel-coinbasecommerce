using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Lifecycle;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application.Interfaces;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Domain.Enums;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Configuration;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions;
using Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Infrastructure.Exceptions.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Application;

/// <summary>
/// Coinbase Commerce payment gateway plugin. A payment is a checkout of the Coinbase Business Checkouts API, the
/// successor of the Commerce charges API (Coinbase Business is the name the vendor uses today): the invoice amount in
/// the invoice currency, a hosted payment page the payer completes in the crypto of their choice, and settlement to the
/// merchant. The plugin reads the checkout when the host asks for the status, refunds it on request and deactivates it
/// when the host cancels the payment. It has no webhook: the SDK gives a callback no way to settle a payment, so
/// settlement is the host's polling of <see cref="GetStatusAsync(string, CancellationToken)"/>, which always reads the
/// state Coinbase holds. It implements <see cref="IPluginStatus"/>, so the admin's Test Connection makes a real
/// authenticated call in the mode of the plugin. Configured from the admin Integrations page through the
/// <c>integration:coinbasecommerce:*</c> settings.
/// </summary>
public sealed class CoinbaseCommercePaymentGateway
    : PaymentGatewayBase, IPaymentPlugin, IPaymentCancelPlugin, IPluginStatus
{
    /// <summary>
    /// The plugin id as declared in plugin.json.
    /// </summary>
    public const string PluginId = "coinbasecommerce";

    /// <summary>
    /// What <see cref="CurrencyCode"/> answers while the currency setting names a currency the plugin does not price
    /// checkouts in. The property cannot answer nothing, so this is a placeholder only: <see cref="AcceptsCurrency"/>
    /// answers false for every currency in that state, whatever the placeholder is.
    /// </summary>
    private const string NoCurrency = "";

    /// <summary>
    /// The most characters of an order number Coinbase takes as a metadata value.
    /// </summary>
    private const int MaxOrderNumberLength = 100;

    /// <summary>
    /// Structured logger, also passed through to the API client.
    /// </summary>
    private readonly ILogger<CoinbaseCommercePaymentGateway> _logger;

    /// <summary>
    /// HTTP client used for every call to Coinbase.
    /// </summary>
    private readonly HttpClient _http;

    /// <summary>
    /// The clock the timeout of every call and the validity of every token run on.
    /// </summary>
    private readonly TimeProvider _time;

    /// <summary>
    /// Reads and checks the saved settings.
    /// </summary>
    private readonly CoinbaseCommerceSettings _settings;

    /// <summary>
    /// Initializes the gateway; called by the plugin activator through its public constructor.
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Factory for the outbound HTTP client.</param>
    public CoinbaseCommercePaymentGateway(
        IConfiguration configuration,
        ILogger<CoinbaseCommercePaymentGateway> logger,
        IHttpClientFactory httpClientFactory)
        : this(configuration, logger, httpClientFactory.CreateClient(PluginId), TimeProvider.System)
    {
    }

    /// <summary>
    /// Test seam: initializes the gateway with an explicit HTTP client and clock. Internal on purpose, so the activator
    /// only ever sees the factory constructor (a bare <see cref="HttpClient"/> is not registered for injection).
    /// </summary>
    /// <param name="configuration">Composed configuration carrying the integration settings.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClient">HTTP client used for Coinbase calls.</param>
    /// <param name="time">The clock the timeout of every call and the validity of every token run on.</param>
    internal CoinbaseCommercePaymentGateway(
        IConfiguration configuration,
        ILogger<CoinbaseCommercePaymentGateway> logger,
        HttpClient httpClient,
        TimeProvider time)
        : base(PluginId, configuration, logger)
    {
        _logger = logger;
        _http = httpClient;
        _time = time;
        _settings = new CoinbaseCommerceSettings(GetConfig);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Never throws, so the host can list gateways whatever is saved: a currency setting the plugin cannot price
    /// checkouts in answers a placeholder, <see cref="AcceptsCurrency"/> refuses every currency, and
    /// <see cref="CreatePaymentAsync"/> refuses the payment with a message that names the setting.
    /// </remarks>
    public string CurrencyCode => ConfiguredCurrency()?.Numeric ?? NoCurrency;

    /// <inheritdoc/>
    /// <remarks>
    /// Only the one currency the setting names is accepted. While the setting names a currency the plugin does not
    /// price checkouts in, no currency is accepted, so the host does not offer the gateway for any invoice. Never
    /// throws.
    /// </remarks>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return ConfiguredCurrency() is { } currency && currency.Numeric == currencyNumeric;
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The amount is not above zero.</exception>
    /// <exception cref="ArgumentException">
    /// The order number is empty or longer than Coinbase takes, or the return URL is not an absolute https address.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase refused the call or could not be reached.</exception>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// Coinbase named no checkout id, an address for the payer that is not its own, or an original amount or currency
    /// that is missing or differs from the one that was asked for.
    /// </exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(instruction),
                instruction.AmountMinor,
                "A payment amount must be positive.");
        }

        if (string.IsNullOrWhiteSpace(instruction.OrderNumber) || instruction.OrderNumber.Length > MaxOrderNumberLength)
        {
            throw new ArgumentException(
                $"The order number must be 1 to {MaxOrderNumberLength} characters.",
                nameof(instruction));
        }

        // https only: Coinbase takes nothing else as a return address, and the payer must not be sent back in clear.
        if (!Uri.TryCreate(instruction.ReturnUrl, UriKind.Absolute, out var returnUri)
            || returnUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new ArgumentException("The return URL must be an absolute https address.", nameof(instruction));
        }

        var currency = _settings.Currency();
        var client = CreateClient(_settings.Mode());
        var idempotencyKey = CoinbaseCommerceRequestIds.ForCheckout(instruction.OrderNumber);
        var checkout = await client.CreateCheckoutAsync(instruction, currency, idempotencyKey, ct);

        if (!CoinbaseCommerceIdentifiers.IsWellFormed(checkout.Id))
        {
            throw new CoinbaseCommerceRefusalException(
                CoinbaseCommerceRefusalKind.MissingCheckoutId,
                "Coinbase Commerce: the answer names no checkout id, or one that Coinbase does not write.");
        }

        // The payer is sent to whatever address Coinbase names; only a Coinbase address may reach the host.
        if (!CoinbaseCommerceHosts.TryReadPaymentPage(checkout.Url, out var paymentPage))
        {
            throw new CoinbaseCommerceRefusalException(
                CoinbaseCommerceRefusalKind.ForeignRedirect,
                "Coinbase Commerce: the answer names an address to send the payer to that is not Coinbase's own.");
        }

        if (!MatchesRequest(checkout, instruction.AmountMinor, currency))
        {
            throw new CoinbaseCommerceRefusalException(
                CoinbaseCommerceRefusalKind.AmountMismatch,
                "Coinbase Commerce: the checkout that was created does not carry the amount that was asked for.");
        }

        return new PaymentSession(checkout.Id, paymentPage.AbsoluteUri);
    }

    /// <inheritdoc/>
    /// <exception cref="ArgumentException">
    /// <paramref name="gatewayOrderId"/> is not a checkout id Coinbase writes.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The checkout is unknown in the mode of the plugin but known in the other mode.
    /// </exception>
    /// <exception cref="CoinbaseCommerceApiException">
    /// Coinbase refused the call, or the look in the other mode, for a reason other than a missing checkout, or could
    /// not be reached.
    /// </exception>
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        RequireCheckoutId(gatewayOrderId);
        var mode = _settings.Mode();
        var reader = new CoinbaseCommerceStatusReader(
            CreateClient(mode),
            ModeCheckFor(mode),
            _settings.Currency(),
            _logger);
        return await reader.ReadAsync(gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Refused: a refund without a host refund id cannot be repeated safely, so the returned task is faulted with a
    /// <see cref="NotSupportedException"/> before any call is made. The host calls
    /// <see cref="RefundAsync(RefundInstruction, CancellationToken)"/> instead.
    /// </remarks>
    /// <returns>A task that is always faulted with a <see cref="NotSupportedException"/>.</returns>
    public Task<string> RefundAsync(string gatewayOrderId, long amountMinor, CancellationToken ct)
    {
        return Task.FromException<string>(new NotSupportedException(
            "A Coinbase Commerce refund needs the host's refund id, so a retry cannot refund twice."));
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The host's <see cref="RefundInstruction.RefundId"/> becomes the idempotency key and, inside the reason, the mark
    /// of the refund. A retry first looks the mark up among the refunds of the checkout and answers the id of the
    /// refund found, so it never refunds twice even after Coinbase has forgotten the key. When the total refunded
    /// already covers this refund and no refund carries the mark, the retry cannot be told from a new refund and
    /// nothing is sent. Coinbase pays the refund back in USDC; the call returns when the refund is accepted, which may
    /// be before it is completed.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="instruction"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    /// The amount is not above zero, or the amount already refunded is negative.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// The checkout id is not one Coinbase writes, or the refund id is blank.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The refund is refused, see <see cref="CoinbaseCommerceRefunds"/>.
    /// </exception>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase refused a call or could not be reached.</exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        RequireCheckoutId(instruction.GatewayOrderId);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);

        // A blank id would protect nothing, so it is refused before any call.
        var refundKey = CoinbaseCommerceRequestIds.ForRefund(instruction.RefundId);
        var mode = _settings.Mode();
        var refunds = new CoinbaseCommerceRefunds(
            CreateClient(mode),
            ModeCheckFor(mode),
            _settings.Currency(),
            _logger);
        return await refunds.RefundAsync(
            instruction.GatewayOrderId,
            instruction.AmountMinor,
            refundKey,
            instruction.AlreadyRefundedMinor,
            ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Deactivates a checkout that is still open, so a payer who still has its page open can no longer pay an invoice
    /// the host has settled another way. A checkout that is already deactivated, expired or failed answers
    /// <see cref="PaymentCancelOutcome.AlreadyCancelled"/> without a call, and one that is being paid or was paid
    /// answers <see cref="PaymentCancelOutcome.NotCancellable"/> and is never touched. Coinbase confirms only the
    /// deactivation of an open checkout, so the checkout is read first and again when Coinbase refuses.
    /// </remarks>
    /// <exception cref="ArgumentException">
    /// <paramref name="gatewayOrderId"/> is not a checkout id Coinbase writes.
    /// </exception>
    /// <exception cref="InvalidOperationException">A setting is missing or wrong.</exception>
    /// <exception cref="CoinbaseCommerceRefusalException">
    /// The checkout is unknown in the mode of the plugin but known in the other mode, the answer is for another
    /// checkout, or the checkout is still open after Coinbase was asked to deactivate it.
    /// </exception>
    /// <exception cref="CoinbaseCommerceApiException">Coinbase failed a call or could not be reached.</exception>
    public async Task<PaymentCancelResult> CancelPaymentAsync(string gatewayOrderId, CancellationToken ct)
    {
        RequireCheckoutId(gatewayOrderId);
        var mode = _settings.Mode();
        var cancellations = new CoinbaseCommerceCancellations(CreateClient(mode), ModeCheckFor(mode), _logger);
        return await cancellations.CancelAsync(gatewayOrderId, ct);
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The check behind the admin's Test Connection button. It makes one authenticated call in the mode of the plugin,
    /// so a rejected API key shows as unavailable and a working key shows the mode it was accepted in. A missing or
    /// malformed setting is unavailable without a call, and a currency the plugin cannot price in makes the plugin
    /// degraded, because the host offers it for no invoice. The detail never carries a key, a token or an answer.
    /// </remarks>
    public async Task<PluginStatusReport> GetStatusAsync(CancellationToken ct)
    {
        CoinbaseCommerceMode mode;
        ICoinbaseCommerceApi client;
        try
        {
            mode = _settings.Mode();
            client = CreateClient(mode);
        }
        catch (InvalidOperationException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, ex.Message);
        }

        var modeName = CoinbaseCommerceModes.Name(mode);
        try
        {
            await client.CheckApiKeyAsync(ct);
        }
        catch (CoinbaseCommerceApiException ex) when (ex.Kind == CoinbaseCommerceFailureKind.Refused)
        {
            // The call carries nothing but the key, so a refusal of it is the key being refused.
            return new PluginStatusReport(
                PluginHealth.Unavailable, $"Coinbase rejected the API key for the {modeName} mode.");
        }
        catch (CoinbaseCommerceApiException ex)
        {
            return new PluginStatusReport(PluginHealth.Unavailable, $"Coinbase could not be asked: {ex.Message}");
        }

        return ConfiguredCurrency() is null
            ? new PluginStatusReport(
                PluginHealth.Degraded,
                $"Coinbase accepted the API key for the {modeName} mode, but the currency setting names a currency "
                + "the plugin does not price checkouts in, so no invoice is offered Coinbase.")
            : new PluginStatusReport(
                PluginHealth.Healthy, $"Coinbase accepted the API key for the {modeName} mode.");
    }

    /// <summary>
    /// Tells whether a created checkout carries what was asked for. It must report its original currency and amount,
    /// and report them exactly: a checkout that reports neither, or only one, cannot be told from a checkout of another
    /// amount, and a status read would never pay it either.
    /// </summary>
    /// <param name="checkout">The checkout Coinbase created.</param>
    /// <param name="amountMinor">The amount that was asked for, in minor units.</param>
    /// <param name="currency">The currency that was asked for.</param>
    /// <returns><see langword="true"/> when the reported currency and amount equal the request.</returns>
    private static bool MatchesRequest(
        CoinbaseCommerceCheckout checkout,
        long amountMinor,
        CoinbaseCommerceCurrency currency)
    {
        return checkout.TryReadOriginalMinor(currency, out var reported) && reported == amountMinor;
    }

    /// <summary>
    /// Refuses an id that is not one Coinbase writes, before it can reach a path.
    /// </summary>
    /// <param name="checkoutId">The checkout id the host named.</param>
    /// <exception cref="ArgumentException">
    /// <paramref name="checkoutId"/> is not a checkout id Coinbase writes.
    /// </exception>
    private static void RequireCheckoutId(string checkoutId)
    {
        if (!CoinbaseCommerceIdentifiers.IsWellFormed(checkoutId))
        {
            throw new ArgumentException("The gateway order id is not a Coinbase checkout id.", nameof(checkoutId));
        }
    }

    /// <summary>
    /// Gets the currency the setting names, if it is one the plugin prices checkouts in.
    /// </summary>
    /// <returns>The currency, or <see langword="null"/> when the setting names any other.</returns>
    private CoinbaseCommerceCurrency? ConfiguredCurrency()
    {
        return CoinbaseCommerceCurrencies.FromAlpha(_settings.CurrencyAlpha());
    }

    /// <summary>
    /// Builds the check that tells a checkout of the other mode from a checkout that never existed.
    /// </summary>
    /// <param name="mode">The mode the plugin is set to.</param>
    /// <returns>The check.</returns>
    private CoinbaseCommerceModeCheck ModeCheckFor(CoinbaseCommerceMode mode)
    {
        return new CoinbaseCommerceModeCheck(mode, () => CreateClient(CoinbaseCommerceModes.Other(mode)));
    }

    /// <summary>
    /// Gets the low-level client for one mode. It holds no state beyond the key and the mode, so it is built per call
    /// and a changed setting takes effect at once. This is the only place a client is built.
    /// </summary>
    /// <param name="mode">The environment the calls go to.</param>
    /// <returns>A configured <see cref="ICoinbaseCommerceApi"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// The API key name or its private key is missing or malformed.
    /// </exception>
    private ICoinbaseCommerceApi CreateClient(CoinbaseCommerceMode mode)
    {
        return new CoinbaseCommerceApiClient(_http, mode, _settings.Signer(_time), _logger, _time);
    }
}
