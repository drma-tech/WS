using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Web;
using WS.API.Core.Models;

namespace WS.API.Core;

public static class HttpRequestDataExtensions
{
    public static async Task<T> GetBody<T>(this HttpRequestData req, CancellationToken cancellationToken) where T : class
    {
        req.Body.Position = 0; //in case of a previous read
        return await JsonSerializer.DeserializeAsync<T>(req.Body, cancellationToken: cancellationToken) ?? throw new NotificationException("The request body is missing.");
    }

    public static async Task<T?> GetRequest<T>(this HttpRequestData req, CancellationToken cancellationToken) where T : RequestBase
    {
        req.Body.Position = 0; //in case of a previous read
        return await JsonSerializer.DeserializeAsync<T>(req.Body, cancellationToken: cancellationToken);
    }

    public static async Task<HttpResponseData> CreateResponse<T>(this HttpRequestData req, T? doc, TtlCache? maxAge, CacheMode mode, CancellationToken cancellationToken) where T : class
    {
        var response = req.CreateResponse();

        if (doc != null)
        {
            response.StatusCode = HttpStatusCode.OK;
            await response.WriteAsJsonAsync(doc, cancellationToken);
        }
        else
        {
            response.StatusCode = HttpStatusCode.NoContent;
        }

        if (maxAge.HasValue)
        {
            var cacheControl = mode switch
            {
                CacheMode.NoCache => "no-cache",
                CacheMode.Private => "private",
                CacheMode.Public => "public",
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, message: null),
            };
            response.Headers.Add("Cache-Control", string.Create(CultureInfo.InvariantCulture, $"{cacheControl}, max-age={(int)maxAge}"));
        }

        return response;
    }

    public static async Task<HttpResponseData> CreateResponse(this HttpRequestData req, string? text, TtlCache? maxAge, CacheMode mode, CancellationToken cancellationToken)
    {
        var response = req.CreateResponse();

        if (text.NotEmpty())
        {
            response.StatusCode = HttpStatusCode.OK;
            response.Headers.Add("Content-Type", "text/plain; charset=utf-8");
            await response.WriteStringAsync(text, cancellationToken);
        }
        else
        {
            response.StatusCode = HttpStatusCode.NoContent;
        }

        if (maxAge.HasValue)
        {
            var cacheControl = mode switch
            {
                CacheMode.NoCache => "no-cache",
                CacheMode.Private => "private",
                CacheMode.Public => "public",
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, message: null),
            };
            response.Headers.Add("Cache-Control", string.Create(CultureInfo.InvariantCulture, $"{cacheControl}, max-age={(int)maxAge}"));
        }

        return response;
    }

    public static async Task<HttpResponseData> CreateResponse(this HttpRequestData req, Stream? stream, TtlCache? maxAge, CacheMode mode, CancellationToken cancellationToken)
    {
        var response = req.CreateResponse();

        if (stream != null)
        {
            response.StatusCode = HttpStatusCode.OK;
            response.Headers.Add("Content-Type", "application/json");
            await stream.CopyToAsync(response.Body, cancellationToken);
        }
        else
        {
            response.StatusCode = HttpStatusCode.NoContent;
        }

        if (maxAge.HasValue)
        {
            var cacheControl = mode switch
            {
                CacheMode.NoCache => "no-cache",
                CacheMode.Private => "private",
                CacheMode.Public => "public",
                _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, message: null),
            };
            response.Headers.Add("Cache-Control", string.Create(CultureInfo.InvariantCulture, $"{cacheControl}, max-age={(int)maxAge}"));
        }

        return response;
    }

    public static async Task<HttpResponseData> CreateResponse(this HttpRequestData req, HttpStatusCode status, string msg, CancellationToken cancellationToken)
    {
        var response = req.CreateResponse(status);
        await response.WriteStringAsync(msg, cancellationToken);
        return response;
    }

    public static async Task<HttpResponseData> CreateResponse<T>(this HttpRequestData req, HttpStatusCode status, T value, CancellationToken cancellationToken)
    {
        var response = req.CreateResponse(status);
        await response.WriteAsJsonAsync(value, cancellationToken);
        return response;
    }

    public static string? GetQueryParameter(this HttpRequestData req, string name, string? pattern = null, string[]? allowedValues = null, bool positiveInteger = false, bool required = true)
    {
        var valueCollection = HttpUtility.ParseQueryString(req.Url.Query);
        var value = valueCollection[name];

        value.ValidateParameter(name, pattern, allowedValues, positiveInteger, required);

        return value;
    }

    public static void ValidateParameter(this string? value, string name, string? pattern = null, string[]? allowedValues = null, bool positiveInteger = false, bool required = true)
    {
        if (value.Empty())
        {
            if (required)
                throw new NotificationException($"Missing required parameter '{name}'.");
            return;
        }

        if (allowedValues != null)
        {
            value = allowedValues.FirstOrDefault(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase)) ??
                throw new NotificationException($"Invalid parameter '{name}'. Allowed values are {string.Join(", ", allowedValues.Select(x => $"'{x}'"))}.");
        }

        if (pattern.NotEmpty() && !Regex.IsMatch(value, pattern, RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1)))
            throw new NotificationException($"Invalid parameter '{name}'. Expected format: {pattern}.");

        if (positiveInteger && (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number <= 0))
            throw new NotificationException($"Invalid parameter '{name}'. Expected a positive integer.");
    }

    public static void LogError(this HttpRequestData req, Exception? ex)
    {
        var logger = req.FunctionContext.GetLogger(req.FunctionContext.FunctionDefinition.Name);

        var valueCollection = HttpUtility.ParseQueryString(req.Url.Query);
        var version = req.Headers.TryGetValues("X-App-Version", out var values) ? values.FirstOrDefault() : null;

        req.Body.Position = 0; //in case of a previous read

        var log = new LogModel
        {
            Params = string.Join('|', valueCollection.AllKeys.Select(key => $"{key}={valueCollection[key]}")),
            AppVersion = version,
        };

        logger.Error(ex, log.Params, log.AppVersion);
    }

    public static void LogWarning(this HttpRequestData req, string? message)
    {
        var logger = req.FunctionContext.GetLogger(req.FunctionContext.FunctionDefinition.Name);

        var valueCollection = HttpUtility.ParseQueryString(req.Url.Query);
        var version = req.Headers.TryGetValues("X-App-Version", out var values) ? values.FirstOrDefault() : null;

        var log = new LogModel
        {
            Message = message,
            Params = string.Join('|', valueCollection.AllKeys.Select(key => $"{key}={valueCollection[key]}")),
            AppVersion = version,
        };

        logger.Warning(log.Message, log.Params, log.AppVersion);
    }

    /// <summary>
    /// Ideally, wait two weeks before forcing a version (this gives most users time to update naturally).
    /// </summary>
    private static readonly DateOnly MinimumSupportedVersion = new(2026, 12, 09);

    public static bool IsOutdated(string? version)
    {
        if (version.Empty())
        {
            return true;
        }

        if (string.Equals(version, "prerendering", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!DateOnly.TryParseExact(version, "yyyy.MM.dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var clientVersion))
        {
            return true;
        }

        if (clientVersion < MinimumSupportedVersion)
        {
            return true;
        }

        return false;
    }
}

public struct Method
{
    public const string Get = "GET";

    public const string Post = "POST";

    public const string Delete = "DELETE";
}