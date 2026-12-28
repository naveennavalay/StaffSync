using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using WebStaffSync.Infrastructure;

namespace WebStaffSync.Controllers
{
    [Authorize(Roles = "Global Administrator")]
    public sealed class PublicHolidayConfigurationMasterDataManagementController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<PublicHolidayConfigurationMasterDataManagementController> _logger;

        public PublicHolidayConfigurationMasterDataManagementController(
            IConfiguration configuration,
            IHttpClientFactory httpClientFactory,
            ILogger<PublicHolidayConfigurationMasterDataManagementController> logger)
        {
            _configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult PublicHolidayConfiguration(string? client)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var clientSlug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(PublicHolidayConfiguration), new { client = clientSlug });

            ViewBag.ClientSlug = clientSlug;
            return View("~/Views/MasterDataManagement/PublicHolidayConfiguration.cshtml");
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> PublicHolidayConfigurationData(
            int calendarYear, string? client, CancellationToken cancellationToken)
        {
            if (calendarYear < 2000 || calendarYear > 2100)
                return Task.FromResult<IActionResult>(
                    BadRequest(new { success = false, message = "A valid calendar year is required." }));

            return ForwardAsync(
                HttpMethod.Get,
                $"api/public-holidays/{calendarYear}",
                null,
                client,
                cancellationToken);
        }

        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> PublicHolidayTypes(string? client, CancellationToken cancellationToken)
        {
            return ForwardAsync(
                HttpMethod.Get,
                "api/public-holidays/types",
                null,
                client,
                cancellationToken);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> UpdatePublicHoliday(
            [FromBody] PublicHolidayUpdateRequest model,
            string? client,
            CancellationToken cancellationToken)
        {
            if (model == null)
                return Task.FromResult<IActionResult>(
                    BadRequest(new { success = false, message = "Invalid holiday details." }));

            if (model.PubHolDetID <= 0 ||
                string.IsNullOrWhiteSpace(model.PubHolidayTitle) ||
                model.PubHolidayTitle.Trim().Length > 200 ||
                model.PubHolTypeID <= 0 ||
                model.PubHolDate == default(DateTime))
            {
                return Task.FromResult<IActionResult>(
                    BadRequest(new { success = false, message = "Enter a valid holiday name, date and holiday type." }));
            }

            return ForwardAsync(
                HttpMethod.Put,
                "api/public-holidays/update",
                model,
                client,
                cancellationToken);
        }

        private async Task<IActionResult> ForwardAsync(
            HttpMethod method,
            string apiPath,
            object? body,
            string? client,
            CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
                return BadRequest(new { success = false, message = "Use the canonical tenant URL and retry." });

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                return StatusCode(500, new
                {
                    success = false,
                    message = "IntegrationService:ProfileApiKey is not configured."
                });

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                using var request = new HttpRequestMessage(method, apiPath);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                if (body != null)
                    request.Content = new StringContent(
                        System.Text.Json.JsonSerializer.Serialize(body),
                        System.Text.Encoding.UTF8,
                        "application/json");

                using var response = await api.SendAsync(
                    request, HttpCompletionOption.ResponseContentRead, cancellationToken);

                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                return new ContentResult
                {
                    Content = content,
                    ContentType = "application/json; charset=utf-8",
                    StatusCode = (int)response.StatusCode
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Public holiday API request failed: {ApiPath}", apiPath);
                return StatusCode(502, new
                {
                    success = false,
                    message = "Unable to communicate with the public holiday service. Please try again."
                });
            }
        }
    }

    public sealed class PublicHolidayUpdateRequest
    {
        public int PubHolDetID { get; set; }
        public string PubHolidayTitle { get; set; } = string.Empty;
        public DateTime PubHolDate { get; set; }
        public int PubHolTypeID { get; set; }
        public bool IsFestival { get; set; }
    }
}
