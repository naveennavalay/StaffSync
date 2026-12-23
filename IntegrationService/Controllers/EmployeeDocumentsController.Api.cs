using DALStaffSync;
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Formatting;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Web;
using System.Web.Http;

namespace IntegrationService.Controllers
{
    [RoutePrefix("api/employee-documents")]
    public sealed class EmployeeDocumentsController : ApiController
    {
        [HttpPost]
        [Route("upload/{adminEmployeeId:int}/{employeeId:int}")]
        public async Task<IHttpActionResult> Upload(int adminEmployeeId, int employeeId)
        {
            if (!IsTrustedWebStaffSyncRequest())
                return Content(HttpStatusCode.Unauthorized, new { success = false, message = "The document upload request is not authorised." });
            if (adminEmployeeId <= 0 || employeeId <= 0)
                return BadRequest("A valid administrator and employee are required.");
            if (!Request.Content.IsMimeMultipartContent())
                return BadRequest("A multipart document upload is required.");

            string savedPath = null;
            try
            {
                var employeeDal = new clsEmployeeMaster();
                int clientId = employeeDal.GetEmployeeClientID(adminEmployeeId);
                if (clientId <= 0 || employeeDal.GetEmployeeClientID(employeeId) != clientId)
                    return NotFound();

                var employee = employeeDal.GetSelectedEmployeeInfo(employeeId);
                if (employee == null || string.IsNullOrWhiteSpace(employee.EmpCode))
                    return NotFound();

                var provider = new MultipartMemoryStreamProvider();
                await Request.Content.ReadAsMultipartAsync(provider);
                var file = provider.Contents.FirstOrDefault(x =>
                    string.Equals(x.Headers.ContentDisposition.Name?.Trim('"'), "document", StringComparison.OrdinalIgnoreCase));
                if (file == null) return BadRequest("Please select a document to upload.");

                var originalName = Path.GetFileName(file.Headers.ContentDisposition.FileName?.Trim('"') ?? "document");
                var extension = Path.GetExtension(originalName).ToLowerInvariant();
                var allowed = new[] { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".png", ".jpg", ".jpeg", ".txt" };
                if (!allowed.Contains(extension))
                    return BadRequest("Unsupported document type. Please upload PDF, Word, Excel, PNG, JPG or TXT.");
                var bytes = await file.ReadAsByteArrayAsync();
                if (bytes == null || bytes.Length == 0) return BadRequest("The selected document is empty.");
                if (bytes.Length > 10 * 1024 * 1024) return BadRequest("The selected document exceeds the 10 MB limit.");

                var uploadFolder = HttpContext.Current.Server.MapPath("~/uploadedfiles");
                Directory.CreateDirectory(uploadFolder);
                var safeName = Path.GetFileNameWithoutExtension(originalName);
                foreach (var invalid in Path.GetInvalidFileNameChars()) safeName = safeName.Replace(invalid, '_');
                var storedName = (clientId + "-" + employee.EmpCode + "-" + safeName + extension).ToLowerInvariant();
                savedPath = Path.Combine(uploadFolder, storedName);
                File.WriteAllBytes(savedPath, bytes);

                // Keep the relative path format used by the desktop upload workflow.
                var relativePath = @"\uploadedfiles\" + storedName;
                var documentDal = new clsUploadDocuments();
                int documentId = documentDal.InsertDocumentUpload(
                    storedName, extension, DateTime.Now, relativePath, false);

                if (documentId <= 0)
                {
                    if (File.Exists(savedPath)) File.Delete(savedPath);
                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The document record could not be saved."
                    });
                }

                // Match the desktop frmEmployeeMaster document-linking workflow.
                // DocUploads stores the document metadata; EmpDocMas links it to this employee.
                var employeeDocumentInfo =
                    documentDal.isDocumentReferenced(employeeId, documentId);

                int employeeDocumentId = 0;

                if (employeeDocumentInfo == null || employeeDocumentInfo.EmpDocumentID <= 0)
                {
                    employeeDocumentId =
                        documentDal.InsertLinkUpdatedDocuments(employeeId, documentId);
                }
                else
                {
                    employeeDocumentId =
                        documentDal.UpdateLinkUpdatedDocuments(
                            employeeDocumentInfo.EmpDocumentID,
                            employeeId,
                            documentId);
                }

                if (employeeDocumentId <= 0)
                {
                    // Keep the uploaded file and DocUploads record for diagnostics.
                    // Do not report success because the employee link was not created.
                    System.Diagnostics.Trace.TraceError(
                        "Document metadata was inserted (DocID {0}) but employee link failed for EmpID {1}.",
                        documentId, employeeId);

                    return Content(HttpStatusCode.Conflict, new
                    {
                        success = false,
                        message = "The document was uploaded, but it could not be linked to the employee. Please check the IntegrationService log.",
                        documentId = documentId
                    });
                }

                return Ok(new
                {
                    success = true,
                    message = "Document uploaded and linked to the employee successfully.",
                    documentId = documentId,
                    employeeDocumentId = employeeDocumentId
                });
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Employee document upload failed for EmpID {0}: {1}", employeeId, ex);
                if (!string.IsNullOrWhiteSpace(savedPath) && File.Exists(savedPath))
                {
                    try { File.Delete(savedPath); } catch { }
                }
                return Content(HttpStatusCode.InternalServerError,
                    new { success = false, message = "The document could not be saved. Please check the IntegrationService log." });
            }
        }

        private bool IsTrustedWebStaffSyncRequest()
        {
            string configuredKey = System.Configuration.ConfigurationManager.AppSettings["WebStaffSyncProfileApiKey"];
            string suppliedKey = Request.Headers.Contains("X-StaffSync-Profile-Key")
                ? Request.Headers.GetValues("X-StaffSync-Profile-Key").FirstOrDefault() : null;
            if (string.IsNullOrWhiteSpace(configuredKey) ||
                configuredKey == "REPLACE_WITH_A_LONG_RANDOM_SECRET" || string.IsNullOrWhiteSpace(suppliedKey))
                return false;
            using (var sha = SHA256.Create())
            {
                var expected = sha.ComputeHash(Encoding.UTF8.GetBytes(configuredKey));
                var actual = sha.ComputeHash(Encoding.UTF8.GetBytes(suppliedKey));
                int difference = expected.Length ^ actual.Length;
                for (int i = 0; i < expected.Length; i++) difference |= expected[i] ^ actual[i];
                return difference == 0;
            }
        }
    }
}
