using System.Net;

namespace Stowage.Service.Tests.Transmission {
    public record RecordedRequest(string Url, string Body, string? Authorization, string? SessionId);

    public class FakeHttpMessageHandler : HttpMessageHandler {
        readonly Queue<Func<HttpResponseMessage>> responses = new();

        public List<RecordedRequest> Requests { get; } = [];

        public void Enqueue(HttpStatusCode status, string body, string? sessionId = null) {
            responses.Enqueue(() => {
                HttpResponseMessage response = new(status) { Content = new StringContent(body) };
                if(sessionId != null) {
                    response.Headers.Add("X-Transmission-Session-Id", sessionId);
                }

                return response;
            });
        }

        public void EnqueueFailure(Exception exception) {
            responses.Enqueue(() => throw exception);
        }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) {
            cancellationToken.ThrowIfCancellationRequested();
            string body = await request.Content!.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(
                request.RequestUri!.ToString(),
                body,
                request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("X-Transmission-Session-Id", out IEnumerable<string>? values)
                    ? values.Single()
                    : null));
            return responses.Dequeue()();
        }
    }
}
