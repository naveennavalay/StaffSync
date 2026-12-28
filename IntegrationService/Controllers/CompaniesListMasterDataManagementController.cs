using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Net;
using System.Web.Http;
using DALStaffSync;
using ModelStaffSync;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/companies-list-master-data-management")]
    public class CompaniesListMasterDataManagementController : ApiController
    {
        private readonly clsLastCompanyMas _dal = new clsLastCompanyMas();

        [HttpGet, Route("list")]
        public IHttpActionResult GetList()
        {
            try
            {
                DataTable dt = _dal.GetLastCompDetMasList();
                var items = dt.AsEnumerable().Select(r => new LastCompanyMasterModel
                {
                    LastCompanyInfoID = Convert.ToInt32(r["LastCompanyInfoID"]),
                    LastCompanyCode = Convert.ToString(r["LastCompanyCode"]) ?? "",
                    LastCompanyTitle = Convert.ToString(r["LastCompanyTitle"]) ?? "",
                    LastCompanyAddress = Convert.ToString(r["Address"]) ?? "",
                    IsActive = r["IsActive"] != DBNull.Value && Convert.ToBoolean(r["IsActive"]),
                    IsDeleted = r["IsDeleted"] != DBNull.Value && Convert.ToBoolean(r["IsDeleted"])
                }).ToList();
                return Ok(new { success = true, items });
            }
            catch (Exception ex) { return Content(HttpStatusCode.InternalServerError, new { success = false, message = ex.Message }); }
        }

        [HttpPost, Route("create")]
        public IHttpActionResult Create(LastCompanyMasterModel model)
        {
            if (model == null || string.IsNullOrWhiteSpace(model.LastCompanyTitle) || string.IsNullOrWhiteSpace(model.LastCompanyAddress))
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "Company Title and Company Address are required." });
            try
            {
                if (TitleExists(model.LastCompanyTitle, 0))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A company with this title already exists." });
                int id = _dal.InsertLastCompDetMas("", model.LastCompanyTitle.Trim(), model.LastCompanyAddress.Trim(), model.IsActive, false);
                if (id <= 0) return Content(HttpStatusCode.BadRequest, new { success = false, message = "Company could not be created." });
                return Ok(new { success = true, message = "Company created successfully.", id });
            }
            catch (Exception ex) { return Content(HttpStatusCode.InternalServerError, new { success = false, message = ex.Message }); }
        }

        [HttpPost, Route("update")]
        public IHttpActionResult Update(LastCompanyMasterModel model)
        {
            if (model == null || model.LastCompanyInfoID <= 0 || string.IsNullOrWhiteSpace(model.LastCompanyTitle) || string.IsNullOrWhiteSpace(model.LastCompanyAddress))
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "Company ID, Title and Address are required." });
            try
            {
                if (TitleExists(model.LastCompanyTitle, model.LastCompanyInfoID))
                    return Content(HttpStatusCode.Conflict, new { success = false, message = "A company with this title already exists." });
                DataTable dt = _dal.GetLastCompDetMasList();
                DataRow row = dt.AsEnumerable().FirstOrDefault(r => Convert.ToInt32(r["LastCompanyInfoID"]) == model.LastCompanyInfoID);
                if (row == null) return Content(HttpStatusCode.NotFound, new { success = false, message = "Company was not found." });
                string code = Convert.ToString(row["LastCompanyCode"]) ?? "";
                int changed = _dal.UpdateLastCompDetMas(
                    model.LastCompanyInfoID, code, model.LastCompanyTitle.Trim(),
                    model.LastCompanyAddress.Trim(), model.IsActive, false);

                if (changed > 0)
                    return Ok(new { success = true, message = "Company updated successfully." });

                return Content(HttpStatusCode.BadRequest,
                    new { success = false, message = "No company details were updated." });
            }
            catch (Exception ex) { return Content(HttpStatusCode.InternalServerError, new { success = false, message = ex.Message }); }
        }

        [HttpPost, Route("status")]
        public IHttpActionResult UpdateStatus(LastCompanyMasterModel model)
        {
            if (model == null || model.LastCompanyInfoID <= 0)
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "A valid Company ID is required." });

            try
            {
                DataTable dt = _dal.GetLastCompDetMasList();
                DataRow row = dt.AsEnumerable().FirstOrDefault(r =>
                    Convert.ToInt32(r["LastCompanyInfoID"]) == model.LastCompanyInfoID);

                if (row == null)
                    return Content(HttpStatusCode.NotFound, new { success = false, message = "Company was not found." });

                string code = Convert.ToString(row["LastCompanyCode"]) ?? "";
                string title = Convert.ToString(row["LastCompanyTitle"]) ?? "";
                string address = Convert.ToString(row["Address"]) ?? "";
                bool isDeleted = row["IsDeleted"] != DBNull.Value && Convert.ToBoolean(row["IsDeleted"]);

                int changed = _dal.UpdateLastCompDetMas(
                    model.LastCompanyInfoID, code, title, address, model.IsActive, isDeleted);

                if (changed > 0)
                    return Ok(new { success = true, message = model.IsActive ? "Company enabled successfully." : "Company disabled successfully." });

                return Content(HttpStatusCode.BadRequest, new { success = false, message = "Company status was not updated." });
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError, new { success = false, message = ex.Message });
            }
        }

        [HttpPost, Route("delete")]
        public IHttpActionResult Delete(LastCompanyMasterModel model)
        {
            if (model == null || model.LastCompanyInfoID <= 0)
                return Content(HttpStatusCode.BadRequest, new { success = false, message = "A valid Company ID is required." });
            try
            {
                int changed = _dal.DeleteLastCompDetMas(model.LastCompanyInfoID);

                if (changed > 0)
                    return Ok(new { success = true, message = "Company deleted successfully." });

                return Content(HttpStatusCode.NotFound,
                    new { success = false, message = "Company was not found." });
            }
            catch (Exception ex) { return Content(HttpStatusCode.InternalServerError, new { success = false, message = ex.Message }); }
        }

        private bool TitleExists(string title, int excludeId)
        {
            return _dal.GetLastCompDetMasList().AsEnumerable().Any(r =>
                Convert.ToInt32(r["LastCompanyInfoID"]) != excludeId &&
                string.Equals(Convert.ToString(r["LastCompanyTitle"])?.Trim(), title.Trim(), StringComparison.OrdinalIgnoreCase));
        }
    }
}