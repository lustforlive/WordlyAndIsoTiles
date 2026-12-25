using System.Net;
using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты клиента Datamuse API на «замороженном» HttpClient:
/// разбор массива {word, score, tags} и поведение при ошибках.
/// </summary>
public class DatamuseApiServiceTests
{
    private const string SynonymsJson =
        """
        [
          { "word": "greeting", "score": 5231, "tags": ["n"] },
          { "word": "salutation", "score": 1874, "tags": ["n"] },
          { "word": "", "score": 12, "tags": [] }
        ]
        """;

    [Fact]
    public async Task GetSynonymsAsync_ParsesWordsAndSkipsEmpty()
    {
        var api = new DatamuseApiService(HttpReturning(SynonymsJson));

        var synonyms = await api.GetSynonymsAsync("hello");

        Assert.Equal(["greeting", "salutation"], synonyms);
    }

    [Fact]
    public async Task GetSynonymsAsync_RespectsMaxParameter()
    {
        string? requestedQuery = null;
        var handler = new FakeHandler(request =>
        {
            requestedQuery = request.RequestUri!.Query;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("[]")
            };
        });
        var api = new DatamuseApiService(new HttpClient(handler));

        await api.GetSynonymsAsync("hello", max: 3);

        Assert.Contains("rel_syn=hello", requestedQuery);
        Assert.Contains("max=3", requestedQuery);
    }

    [Fact]
    public async Task Query_ErrorStatus_ReturnsEmptyList()
    {
        var api = new DatamuseApiService(HttpReturning("error", HttpStatusCode.InternalServerError));

        Assert.Empty(await api.GetSynonymsAsync("hello"));
        Assert.Empty(await api.GetAntonymsAsync("hello"));
        Assert.Empty(await api.GetRelatedWordsAsync("hello"));
    }

    [Fact]
    public async Task Query_NetworkFailure_ReturnsEmptyList()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("offline"));
        var api = new DatamuseApiService(new HttpClient(handler));

        Assert.Empty(await api.GetSynonymsAsync("hello"));
    }

    private static HttpClient HttpReturning(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new(new FakeHandler(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent(body)
        }));

    /// <summary>Заглушка HttpMessageHandler: перехватывает запросы, не выходя в сеть.</summary>
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(responder(request));
    }
}
