using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class EmployeeDocumentsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<EmployeeDocumentsController> _logger;

        public EmployeeDocumentsController(IConfiguration configuration,
            IHttpClientFactory httpClientFactory, ILogger<EmployeeDocumentsController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(11 * 1024 * 1024)]
        public async Task<IActionResult> Upload(string? client, int employeeId, IFormFile document,
            CancellationToken cancellationToken)
        {
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
                return StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();
            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!int.TryParse(idText, out int adminEmployeeId) || adminEmployeeId <= 0)
                return Challenge();
            if (employeeId <= 0 || document == null || document.Length == 0)
                return BadRequest(new { success = false, message = "Please select a document to upload." });
            if (document.Length > 10 * 1024 * 1024)
                return BadRequest(new { success = false, message = "The selected document exceeds the 10 MB limit." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var content = new MultipartFormDataContent();
                using var fileContent = new StreamContent(document.OpenReadStream());
                fileContent.Headers.ContentType = new MediaTypeHeaderValue(
                    string.IsNullOrWhiteSpace(document.ContentType) ? "application/octet-stream" : document.ContentType);
                content.Add(fileContent, "document", Path.GetFileName(document.FileName));

                using var request = new HttpRequestMessage(HttpMethod.Post,
                    $"api/employee-documents/upload/{adminEmployeeId}/{employeeId}");
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = content;

                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Document upload failed for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway,
                    new { success = false, message = "The document could not be uploaded because the profile service is unavailable." });
            }
        }
    }
}
