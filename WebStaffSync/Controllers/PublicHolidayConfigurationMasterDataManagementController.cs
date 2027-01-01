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
    /// <summary>
    /// MVC endpoints for the Public Holiday Configuration page.
    /// Browser requests are proxied through WebStaffSync to IntegrationService.
    /// The browser never receives the IntegrationService profile API key.
    /// </summary>
    [Authorize]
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
            if (!TenantRouteHelper.TryResolve(client, _configuration, out var slug, out var redirect))
                return NotFound();

            if (redirect)
                return RedirectToAction(nameof(PublicHolidayConfiguration), new { client = slug });

            ViewBag.ClientSlug = slug;
            ViewBag.EmployeeName = User.Identity?.Name ?? "Employee";

            return View("~/Views/MasterDataManagement/PublicHolidayConfiguration.cshtml");
        }

        /// <summary>
        /// Returns holiday records for the calendar year passed by the year selector.
        /// Example: calendarYear=2027 represents the 2026-2027 dropdown label.
        /// </summary>
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> PublicHolidayConfigurationData(
            int calendarYear,
            string? client,
            CancellationToken cancellationToken)
        {
            if (calendarYear < 2000 || calendarYear > 2100)
                return Task.FromResult<IActionResult>(
                    BadRequest(new { success = false, message = "A valid holiday year is required." }));

            return ForwardAsync(
                HttpMethod.Get,
                calendarYear.ToString(),
                null,
                client,
                cancellationToken);
        }

        /// <summary>
        /// Returns holiday types for the editor dropdown.
        /// </summary>
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public Task<IActionResult> PublicHolidayTypes(
            string? client,
            CancellationToken cancellationToken)
        {
            return ForwardAsync(
                HttpMethod.Get,
                "types",
                null,
                client,
                cancellationToken);
        }

        /// <summary>
        /// Updates the selected public holiday. The request token is validated
        /// before forwarding the request to IntegrationService.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> UpdatePublicHoliday(
            [FromBody] JsonElement input,
            string? client,
            CancellationToken cancellationToken)
        {
            if (input.ValueKind != JsonValueKind.Object)
            {
                return Task.FromResult<IActionResult>(
                    BadRequest(new { success = false, message = "Invalid public holiday information." }));
            }

            return ForwardAsync(
                HttpMethod.Post,
                "update",
                input,
                client,
                cancellationToken);
        }

        private async Task<IActionResult> ForwardAsync(
            HttpMethod method,
            string operation,
            JsonElement? input,
            string? client,
            CancellationToken cancellationToken)
        {
            if (!TenantRouteHelper.TryResolve(client, _configuration, out _, out var redirect))
                return NotFound();

            if (redirect)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "Use the canonical tenant URL and retry."
                });
            }

            var apiKey = _configuration["IntegrationService:ProfileApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                return StatusCode(500, new
                {
                    success = false,
                    message = "IntegrationService:ProfileApiKey is not configured."
                });
            }

            try
            {
                var api = _httpClientFactory.CreateClient("IntegrationService");
                var relativeUrl = "api/public-holidays/" + operation;

                using var request = new HttpRequestMessage(method, relativeUrl);
                request.Headers.Add("X-StaffSync-Profile-Key", apiKey);

                if (input.HasValue)
                {
                    request.Content = new StringContent(
                        input.Value.GetRawText(),
                        Encoding.UTF8,
                        "application/json");
                }

                using var response = await api.SendAsync(
                    request,
                    HttpCompletionOption.ResponseContentRead,
                    cancellationToken);

                var body = await response.Content.ReadAsStringAsync(cancellationToken);

                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json; charset=utf-8",
                    Content = string.IsNullOrWhiteSpace(body) ? "{}" : body
                };
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Public holiday request {Operation} failed.",
                    operation);

                return StatusCode((int)HttpStatusCode.BadGateway, new
                {
                    success = false,
                    message = "Public Holiday service is currently unavailable. Please try again."
                });
            }
        }
    }
}
