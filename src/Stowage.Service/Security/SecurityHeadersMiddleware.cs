namespace Stowage.Service.Security {
    public class SecurityHeadersMiddleware(RequestDelegate next) {
        const string ContentSecurityPolicy =
            "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:";

        public Task InvokeAsync(HttpContext context) {
            IHeaderDictionary headers = context.Response.Headers;
            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["Referrer-Policy"] = "no-referrer";
            headers["Content-Security-Policy"] = ContentSecurityPolicy;
            return next(context);
        }
    }
}
