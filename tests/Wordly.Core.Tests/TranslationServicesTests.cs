using System.Net;
using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты перевода через открытый эндпоинт Google Translate
/// и композитного сервиса с проверкой кириллицы и fallback.
/// </summary>
public class TranslationServicesTests
{
    private const string GoogleJson =
        """
        [[["привет","hello",null,null,10]],null,"en",[["hello",null,[["привет",10,true,false]]]],[]]
        """;

    private const string GoogleMultiSegmentJson =
        """
        [[["доброе утро","good ",null,null,10],["утро","morning",null,null,10]],null,"en"]
        """;

    [Fact]
    public async Task GoogleTranslate_ParsesResponse_ReturnsLowercaseTranslation()
    {
        var api = new GoogleTranslateService(HttpReturning(GoogleJson));

        Assert.Equal("привет", await api.TranslateAsync("Hello", "ru"));
    }

    [Fact]
    public async Task GoogleTranslate_ConcatenatesSegments()
    {
        var api = new GoogleTranslateService(HttpReturning(GoogleMultiSegmentJson));

        Assert.Equal("доброе утроутро", await api.TranslateAsync("good morning", "ru"));
    }

    [Fact]
    public async Task GoogleTranslate_BuildsCorrectUrl()
    {
        string? url = null;
        var handler = new FakeHandler(request =>
        {
            url = request.RequestUri!.AbsoluteUri;
            return Json(GoogleJson);
        });
        var api = new GoogleTranslateService(new HttpClient(handler));

        // учим немецкий: карточки на немецком, ответ по-русски
        await api.TranslateAsync("good morning", "de");

        Assert.Contains("client=gtx", url);
        Assert.Contains("sl=de", url);
        Assert.Contains("tl=ru", url);
        Assert.Contains("q=good%20morning", url);
    }

    [Fact]
    public async Task GoogleTranslate_ErrorStatus_ReturnsNull()
    {
        var api = new GoogleTranslateService(HttpReturning("error", HttpStatusCode.Forbidden));

        Assert.Null(await api.TranslateAsync("hello", "ru"));
    }

    [Fact]
    public async Task GoogleTranslate_NetworkFailure_ReturnsNull()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("offline"));
        var api = new GoogleTranslateService(new HttpClient(handler));

        Assert.Null(await api.TranslateAsync("hello", "ru"));
    }

    [Fact]
    public async Task GoogleReverse_ParsesResponse_ReturnsWordInTargetLanguage()
    {
        const string json = """[[["se méfier","остерегаться",null,null,10]],null,"ru"]""";
        var api = new GoogleTranslateService(HttpReturning(json));

        Assert.Equal("se méfier", await api.TranslateFromRussianAsync("остерегаться", "fr"));
    }

    [Fact]
    public async Task GoogleReverse_BuildsCorrectUrl()
    {
        const string json = """[[["house","дом",null,null,10]],null,"ru"]""";
        string? url = null;
        var handler = new FakeHandler(request =>
        {
            url = request.RequestUri!.AbsoluteUri;
            return Json(json);
        });
        var api = new GoogleTranslateService(new HttpClient(handler));

        await api.TranslateFromRussianAsync("дом", "en");

        Assert.Contains("sl=ru", url);
        Assert.Contains("tl=en", url);
        Assert.Contains("q=%D0%B4%D0%BE%D0%BC", url);
    }

    [Fact]
    public async Task GoogleReverse_CyrillicResult_IsRejected()
    {
        // API вернул исходное русское слово вместо перевода
        const string json = """[[["дом","дом",null,null,10]],null,"ru"]""";
        var api = new GoogleTranslateService(HttpReturning(json));

        Assert.Null(await api.TranslateFromRussianAsync("дом", "fr"));
    }

    [Fact]
    public async Task ReverseService_EmbeddedDictionaryHit_DoesNotCallNetwork()
    {
        var offline = new HttpClient(new FakeHandler(_ => throw new HttpRequestException("offline")));
        var service = new ReverseTranslationService(
            new EmbeddedDictionaryService(),
            new MyMemoryTranslationService(offline),
            new GoogleTranslateService(offline));

        var words = await service.FindWordsAsync("дом", "fr");

        Assert.Contains("maison", words);
    }

    [Fact]
    public async Task ReverseService_NetworkFallback_WhenDictionaryMisses()
    {
        var googleJson = """[[["se méfier","остерегаться",null,null,10]],null,"ru"]""";
        var myMemoryFail = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)));
        var google = new HttpClient(new FakeHandler(_ => Json(googleJson)));
        var service = new ReverseTranslationService(
            new EmbeddedDictionaryService(),
            new MyMemoryTranslationService(myMemoryFail),
            new GoogleTranslateService(google));

        var words = await service.FindWordsAsync("остерегаться", "fr");

        Assert.Equal(["se méfier"], words);
    }

    [Fact]
    public async Task Fallback_FirstSourceJunk_UsesSecond()
    {
        // MyMemory вернул транслитерацию — Google-перевод должен спасти
        var primary = new StubTranslator("chuvstvo goloda");  // латиница — мусор
        var secondary = new StubTranslator("чувство голода");
        var fallback = new FallbackTranslationService(primary, secondary);

        Assert.Equal("чувство голода", await fallback.TranslateAsync("hungry", "ru"));
    }

    [Fact]
    public async Task Fallback_FirstSourceGood_SecondNotUsed()
    {
        var primary = new StubTranslator("дом");
        var secondary = new ThrowingTranslator();
        var fallback = new FallbackTranslationService(primary, secondary);

        Assert.Equal("дом", await fallback.TranslateAsync("house", "ru"));
    }

    [Fact]
    public async Task Fallback_AllSourcesJunk_ReturnsNull()
    {
        var fallback = new FallbackTranslationService(
            new StubTranslator("chuvstvo goloda"),
            new StubTranslator("MYMEMORY WARNING: quota"));

        Assert.Null(await fallback.TranslateAsync("hungry", "ru"));
    }

    [Fact]
    public async Task Fallback_EmptyInput_ReturnsNullWithoutSources()
    {
        var primary = new ThrowingTranslator();
        var fallback = new FallbackTranslationService(primary);

        Assert.Null(await fallback.TranslateAsync("  ", "ru"));
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(body)
    };

    private static HttpClient HttpReturning(string body, HttpStatusCode status = HttpStatusCode.OK) =>
        new(new FakeHandler(_ => new HttpResponseMessage(status) { Content = new StringContent(body) }));

    private class StubTranslator(string? result) : ITranslationApiService
    {
        public Task<string?> TranslateAsync(string englishWord, string targetLanguage) =>
            Task.FromResult<string?>(string.IsNullOrWhiteSpace(englishWord) ? null : result);
    }

    private class ThrowingTranslator : ITranslationApiService
    {
        public Task<string?> TranslateAsync(string englishWord, string targetLanguage) =>
            throw new InvalidOperationException("не должен вызываться");
    }

    private class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
