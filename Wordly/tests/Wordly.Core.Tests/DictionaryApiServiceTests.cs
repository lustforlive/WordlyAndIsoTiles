using System.Net;
using Wordly.Core.Models;
using Wordly.Core.Services;
using Xunit;

namespace Wordly.Core.Tests;

/// <summary>
/// Тесты клиента Free Dictionary API на «замороженном» HttpClient:
/// проверяем разбор JSON-ответа и сборку карточки слова без реальной сети.
/// </summary>
public class DictionaryApiServiceTests
{
    private const string ApiJson = """
    [
      {
        "word": "hello",
        "phonetic": "həˈləʊ",
        "phonetics": [
          { "text": "həˈləʊ", "audio": "//example.com/hello.mp3" },
          { "text": "", "audio": "" }
        ],
        "meanings": [
          {
            "partOfSpeech": "noun",
            "definitions": [
              {
                "definition": "An utterance of “hello”.",
                "example": "I said hello to her.",
                "synonyms": ["greeting"]
              }
            ]
          },
          {
            "partOfSpeech": "verb",
            "definitions": [
              { "definition": "To greet with “hello”." }
            ]
          }
        ]
      }
    ]
    """;

    [Fact]
    public async Task LookupWordAsync_ParsesResponseIntoWordEntry()
    {
        var api = new DictionaryApiService(HttpReturning(ApiJson));

        var entry = await api.LookupWordAsync("Hello");

        Assert.NotNull(entry);
        Assert.Equal("hello", entry!.Word); // приведено к нижнему регистру
        Assert.Equal("An utterance of “hello”.", entry.Definition);
        Assert.Equal("noun", entry.PartOfSpeech);
        Assert.Equal("həˈləʊ", entry.Phonetic);
        Assert.Equal("https://example.com/hello.mp3", entry.AudioUrl); // добавлена схема
        Assert.Equal("I said hello to her.", entry.Example);
        Assert.Contains("greeting", entry.Synonyms);
    }

    [Fact]
    public async Task LookupWordAsync_404_ReturnsNull()
    {
        var api = new DictionaryApiService(HttpReturning("Not Found", HttpStatusCode.NotFound));

        var entry = await api.LookupWordAsync("zzzzzz");

        Assert.Null(entry);
    }

    [Fact]
    public async Task LookupWordAsync_EmptyInput_ReturnsNullWithoutRequest()
    {
        var api = new DictionaryApiService(HttpReturning(ApiJson));

        var entry = await api.LookupWordAsync("   ");

        Assert.Null(entry);
    }

    [Fact]
    public async Task LookupWordAsync_NetworkError_ReturnsNullInsteadOfThrowing()
    {
        var handler = new FakeHandler(_ => throw new HttpRequestException("boom"));
        var api = new DictionaryApiService(new HttpClient(handler));

        var entry = await api.LookupWordAsync("anything");

        Assert.Null(entry);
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
