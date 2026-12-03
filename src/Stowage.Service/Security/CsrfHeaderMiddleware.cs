namespace Stowage.Service.Security {
    public class CsrfHeaderMiddleware(RequestDelegate next) {
        public const string HeaderName = "X-Stowage-Request";
        const string HeaderValue = "1";

        public Task InvokeAsync(HttpContext context) {
            HttpRequest request = context.Request;
            bool isApi = request.Path.StartsWithSegments("/api");
            bool isSafe = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method);
            if(isApi && !isSafe && request.Headers[HeaderName] != HeaderValue) {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                return Task.CompletedTask;
            }

            return next(context);
        }
    }
}
