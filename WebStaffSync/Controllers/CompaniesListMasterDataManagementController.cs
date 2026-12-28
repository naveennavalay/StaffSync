using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;

namespace WebStaffSync.Controllers
{
    [Route("{client?}/CompaniesListMasterDataManagement")]
    public class CompaniesListMasterDataManagementController : Controller
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private const string ApiPath = "api/companies-list-master-data-management/";

        public CompaniesListMasterDataManagementController(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
        }

        [HttpGet("")]
        public IActionResult CompaniesList(string? client = null)
        {
            ViewBag.ClientSlug = client ?? "";
            return View("~/Views/MasterDataManagement/CompaniesList.cshtml");
        }

        [HttpGet("CompaniesListData")]
        public async Task<IActionResult> CompaniesListData()
            => await ForwardAsync(HttpMethod.Get, "list", null);

        [HttpPost("CreateCompany")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateCompany([FromBody] JsonElement body)
            => await ForwardAsync(HttpMethod.Post, "create", body);

        [HttpPost("UpdateCompany")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCompany([FromBody] JsonElement body)
            => await ForwardAsync(HttpMethod.Post, "update", body);

        [HttpPost("UpdateCompanyStatus")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateCompanyStatus([FromBody] JsonElement body)
            => await ForwardAsync(HttpMethod.Post, "status", body);

        [HttpPost("DeleteCompany")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteCompany([FromBody] JsonElement body)
            => await ForwardAsync(HttpMethod.Post, "delete", body);

        private async Task<IActionResult> ForwardAsync(HttpMethod method, string operation, JsonElement? body)
        {
            string baseUrl = _configuration["IntegrationService:BaseUrl"] ?? "";
            if (string.IsNullOrWhiteSpace(baseUrl))
                return StatusCode(500, new { success = false, message = "IntegrationService:BaseUrl is not configured." });

            try
            {
                var client = _httpClientFactory.CreateClient();
                using var request = new HttpRequestMessage(method, new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), ApiPath + operation));
                if (body.HasValue)
                    request.Content = new StringContent(body.Value.GetRawText(), Encoding.UTF8, "application/json");
                using var response = await client.SendAsync(request);
                string json = await response.Content.ReadAsStringAsync();
                return new ContentResult
                {
                    StatusCode = (int)response.StatusCode,
                    ContentType = "application/json",
                    Content = string.IsNullOrWhiteSpace(json) ? "{\"success\":false,\"message\":\"Empty response from IntegrationService.\"}" : json
                };
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { success = false, message = "Unable to communicate with IntegrationService: " + ex.Message });
            }
        }
    }
}