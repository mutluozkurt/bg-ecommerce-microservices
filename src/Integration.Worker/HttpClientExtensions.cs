using System.Net.Http.Json;
using Shared.Web;

namespace IntegrationWorker;

public static class HttpClientExtensions
{
    // Correlation id'yi header olarak taşır, böylece çağrılan servisin logları da aynı id ile yazılır.
    // Başarısız cevapta hata fırlatır; temel sınıf mesajı dead-letter kuyruğuna aktarır.
    public static async Task PostWithCorrelationIdAsync(
        this HttpClient client, string url, object body, Guid correlationId, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Add(CorrelationIdMiddleware.HeaderName, correlationId.ToString());

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
