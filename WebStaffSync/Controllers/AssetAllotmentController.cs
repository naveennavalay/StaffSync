using System;
using System.Net;
using System.Net.Http;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize]
    public sealed class AssetAllotmentController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<AssetAllotmentController> _logger;

        public AssetAllotmentController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<AssetAllotmentController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> AllotmentRequests(string? client, CancellationToken cancellationToken) =>
            ProxyGet(client, "requests", cancellationToken);

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> Statuses(string? client, CancellationToken cancellationToken) =>
            ProxyGet(client, "statuses", cancellationToken);

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> RequestDetails(string? client, int assetRequestId, CancellationToken cancellationToken) =>
            ProxyGet(client, "request/" + assetRequestId, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(
            string? client, [FromBody] SaveModel model, CancellationToken cancellationToken)
        {
            if (model == null || model.AssetRequestId <= 0 || model.Items == null || model.Items.Count == 0)
                return BadRequest(new { success = false, message = "Select an approved Asset Request with allocation rows." });

            if (!TryGetEmployeeId(out int employeeId))
                return Challenge();

            if (!TryResolveClient(client, out IActionResult routeFailure))
                return routeFailure;

            if (!TryGetApiKey(out string apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Post, "api/asset-allotment/save/" + employeeId);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Content = new StringContent(JsonSerializer.Serialize(model), Encoding.UTF8, "application/json");
                using var response = await api.SendAsync(request, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = String.IsNullOrWhiteSpace(body) ? "{\"success\":false,\"message\":\"Asset service returned an empty response.\"}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to save Asset Allotment for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Asset service is currently unavailable." });
            }
        }

        private async Task<IActionResult> ProxyGet(string? client, string apiPath, CancellationToken cancellationToken)
        {
            if (!TryGetEmployeeId(out int employeeId)) return Challenge();
            if (!TryResolveClient(client, out IActionResult routeFailure)) return routeFailure;
            if (!TryGetApiKey(out string apiKey))
                return StatusCode(500, new { success = false, message = "IntegrationService:ProfileApiKey is not configured." });

            string suffix = apiPath.StartsWith("request/", StringComparison.Ordinal)
                ? apiPath + "/" + employeeId
                : apiPath + "/" + employeeId;
            // API route order is employeeId/requestId for details.
            if (apiPath.StartsWith("request/", StringComparison.Ordinal))
                suffix = "request/" + employeeId + "/" + apiPath.Substring("request/".Length);

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(HttpMethod.Get, "api/asset-allotment/" + suffix);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);
                request.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true, NoStore = true };
                using var response = await api.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                var body = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = String.IsNullOrWhiteSpace(body) ? "{\"success\":false,\"message\":\"Asset service returned an empty response.\"}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unable to retrieve Asset Allotment data for employee {EmployeeId}.", employeeId);
                return StatusCode((int)HttpStatusCode.BadGateway, new { success = false, message = "Asset service is currently unavailable." });
            }
        }

        private bool TryGetEmployeeId(out int employeeId) =>
            Int32.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out employeeId) && employeeId > 0;

        private bool TryResolveClient(string? client, out IActionResult failure)
        {
            failure = NotFound(new { success = false, message = "Invalid client route." });
            if (TenantRouteHelper.GetConfiguredSlug(_configuration) is null)
            {
                failure = StatusCode(500, new { success = false, message = "Tenant configuration is missing or invalid." });
                return false;
            }
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return false;
            if (redirect)
            {
                failure = RedirectToAction("Index", "MyAssets", new { client = slug });
                return false;
            }
            failure = null;
            return true;
        }

        private bool TryGetApiKey(out string apiKey)
        {
            apiKey = _configuration["IntegrationService:ProfileApiKey"] ?? String.Empty;
            return !String.IsNullOrWhiteSpace(apiKey);
        }

        public sealed class SaveModel
        {
            public int AssetRequestId { get; set; }
            public System.Collections.Generic.List<SaveItem> Items { get; set; }
        }

        public sealed class SaveItem
        {
            public int EmpAssetAllocationId { get; set; }
            public int AssetId { get; set; }
            public int AssetRequestId { get; set; }
            public decimal AssetRequestQty { get; set; }
            public int CurrentAssetStatusId { get; set; }
            public string CurrentAssetStatusName { get; set; }
            public DateTime IssueDate { get; set; }
            public string IssueRemarks { get; set; }
        }
    }
}
