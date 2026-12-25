using System.Net;
using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты клиента API перевода MyMemory на «замороженном» HttpClient:
/// разбор ответа, предупреждения о квоте, ошибки сети.
/// </summary>
public class MyMemoryTranslationServiceTests
{
    private const string OkJson =
        """
        { "responseData": { "translatedText": "привет" }, "responseStatus": 200 }
        """;

    private const string QuotaWarningJson =
        """
        { "responseData": { "translatedText": "MYMEMORY WARNING: YOU USED ALL AVAILABLE FREE TRANSLATIONS FOR TODAY" }, "responseStatus": 200 }
        """;

    [Fact]
    public async Task Translate_ParsesResponse_ReturnsLowercaseTranslation()
    {
        var api = new MyMemoryTranslationService(HttpReturning(OkJson));

        Assert.Equal("привет", await api.TranslateAsync("Hello", "ru"));
    }

    [Fact]
    public async Task Translate_BuildsCorrectUrl_WithEscapedWord()
    {
        string? url = null;
        var handler = new FakeHandler(request =>
        {
            url = request.RequestUri!.AbsoluteUri;
            return Json(OkJson);
        });
        var api = new MyMemoryTranslationService(new HttpClient(handler));

        // учим немецкий: langpair = de|ru
        await api.TranslateAsync("good morning", "de");

        Assert.Contains("q=good%20morning", url);
        Assert.Contains("langpair=de%7Cru", url);
    }

    [Fact]
    public async Task Translate_QuotaWarning_ReturnsNull()
    {
        var api = new MyMemoryTranslationService(HttpReturning(QuotaWarningJson));

        Assert.Null(await api.TranslateAsync("hello", "ru"));
    }

    [Fact]
    public async Task Translate_MainAnswerTranslit_ReturnsCyrillicFromMatches()
    {
        // реальный случай (hunger): главный сегмент памяти — транслит,
        // но среди совпадений есть правильный кириллический перевод
        var json =
            """
            {
              "responseData": { "translatedText": "CHUVSTVO GOLODA" },
              "responseStatus": 200,
              "matches": [
                { "translation": "CHUVSTVO GOLODA" },
                { "translation": "Голод" }
              ]
            }
            """;
        var api = new MyMemoryTranslationService(HttpReturning(json));

        Assert.Equal("голод", await api.TranslateAsync("hunger", "en"));
    }

    [Fact]
    public async Task Translate_AllMatchesTranslit_ReturnsNull()
    {
        var json =
            """
            {
              "responseData": { "translatedText": "CHUVSTVO GOLODA" },
              "responseStatus": 200,
              "matches": [ { "translation": "CHUVSTVO GOLODA" } ]
            }
            """;
        var api = new MyMemoryTranslationService(HttpReturning(json));

        Assert.Null(await api.TranslateAsync("hunger", "en"));
    }

    [Fact]
    public async Task Translate_ErrorStatus_ReturnsNull()
    {
        var badStatus =
            """
            { "responseData": { "translatedText": "" }, "responseStatus": 403 }
            """;
        var api = new MyMemoryTranslationService(HttpReturning(badStatus));

        Assert.Null(await api.TranslateAsync("hello", "ru"));
    }

    [Fact]
    public async Task Translate_NetworkFailure_ReturnsNull()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("offline"));
        var api = new MyMemoryTranslationService(new HttpClient(handler));

        Assert.Null(await api.TranslateAsync("hello", "ru"));
    }

    [Fact]
    public async Task Translate_EmptyInput_ReturnsWithoutRequest()
    {
        var api = new MyMemoryTranslationService(HttpReturning(OkJson));

        Assert.Null(await api.TranslateAsync("   ", "ru"));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body)
    };

    private static HttpClient HttpReturning(string body) =>
        new(new FakeHandler(_ => Json(body)));

    /// <summary>Заглушка HttpMessageHandler: перехватывает запросы, не выходя в сеть.</summary>
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
