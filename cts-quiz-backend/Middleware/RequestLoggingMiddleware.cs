using System.Text;

namespace cts_quiz_backend.Middleware
{
    public class RequestLoggingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<RequestLoggingMiddleware> _logger;

        public RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Log ALL POST requests
            if (context.Request.Method == "POST")
            {
                Console.WriteLine($"[RequestLogging] ========== POST REQUEST ==========");
                Console.WriteLine($"[RequestLogging] Path: {context.Request.Path}");
                Console.WriteLine($"[RequestLogging] Method: {context.Request.Method}");
                Console.WriteLine($"[RequestLogging] Content-Type: {context.Request.ContentType}");
                Console.WriteLine($"[RequestLogging] Headers: {string.Join(", ", context.Request.Headers.Select(h => $"{h.Key}={h.Value}"))}");
                
                // Enable buffering so we can read the body multiple times
                context.Request.EnableBuffering();

                // Read the request body
                using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, leaveOpen: true);
                var body = await reader.ReadToEndAsync();
                
                // Reset the stream position so the next middleware can read it
                context.Request.Body.Position = 0;

                Console.WriteLine($"[RequestLogging] Body Length: {body.Length}");
                Console.WriteLine($"[RequestLogging] Body: {(body.Length > 2000 ? body.Substring(0, 2000) + "... (truncated)" : body)}");
                Console.WriteLine($"[RequestLogging] =====================================");
            }

            await _next(context);
        }
    }
}
