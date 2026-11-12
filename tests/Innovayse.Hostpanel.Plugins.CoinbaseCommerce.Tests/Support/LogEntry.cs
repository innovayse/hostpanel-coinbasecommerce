using Microsoft.Extensions.Logging;

namespace Innovayse.Hostpanel.Plugins.CoinbaseCommerce.Tests.Support;

/// <summary>
/// One line the plugin wrote to its logger, captured for assertions.
/// </summary>
/// <param name="Level">The level the line was written at.</param>
/// <param name="Template">The message template, with its placeholders still in it.</param>
/// <param name="Message">The formatted message, with the placeholders filled.</param>
internal sealed record LogEntry(LogLevel Level, string Template, string Message);
