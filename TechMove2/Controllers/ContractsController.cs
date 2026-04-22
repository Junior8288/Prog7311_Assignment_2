using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechMove2.Data;
using TechMove2.Models;
using TechMove2.Services;

namespace TechMove2.Controllers
{
    public class ContractsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly IFileService _fileService;

        public ContractsController(AppDbContext db, IFileService fileService)
        {
            _db = db;
            _fileService = fileService;
        }

        // GET: /Contracts
        public async Task<IActionResult> Index()
        {
            var contracts = await _db.Contracts
                .Include(c => c.Client)
                .OrderByDescending(c => c.StartDate)
                .ToListAsync();
            return View(contracts);
        }

        // GET: /Contracts/Search — LINQ filter by date range and status
        public async Task<IActionResult> Search(DateTime? fromDate, DateTime? toDate, ContractStatus? status)
        {
            IQueryable<Contract> query = _db.Contracts.Include(c => c.Client);

            if (fromDate.HasValue)
                query = query.Where(c => c.StartDate >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(c => c.EndDate <= toDate.Value);

            if (status.HasValue)
                query = query.Where(c => c.Status == status.Value);

            // Pass filter values back to view so form stays populated
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate   = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Status   = status;

            var results = await query.OrderByDescending(c => c.StartDate).ToListAsync();
            return View(results);
        }

        // GET: /Contracts/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var contract = await _db.Contracts
                .Include(c => c.Client)
                .Include(c => c.ServiceRequests)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (contract == null) return NotFound();
            return View(contract);
        }

        // GET: /Contracts/Create
        public async Task<IActionResult> Create()
        {
            await PopulateClientsDropdown();
            return View(new Contract { StartDate = DateTime.Today, EndDate = DateTime.Today.AddYears(1) });
        }

        // POST: /Contracts/Create
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Contract contract)
        {
            // IFormFile is NotMapped — remove its validation errors
            ModelState.Remove(nameof(Contract.SignedAgreement));

            if (contract.EndDate <= contract.StartDate)
                ModelState.AddModelError(nameof(Contract.EndDate), "End date must be after start date.");

            if (!ModelState.IsValid)
            {
                await PopulateClientsDropdown(contract.ClientId);
                return View(contract);
            }

            if (contract.SignedAgreement != null && contract.SignedAgreement.Length > 0)
            {
                try
                {
                    var (path, name) = await _fileService.SavePdfAsync(contract.SignedAgreement, "contracts");
                    contract.SignedAgreementPath     = path;
                    contract.SignedAgreementFileName = name;
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(nameof(Contract.SignedAgreement), ex.Message);
                    await PopulateClientsDropdown(contract.ClientId);
                    return View(contract);
                }
            }

            _db.Contracts.Add(contract);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Contract created successfully.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Contracts/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var contract = await _db.Contracts.FindAsync(id);
            if (contract == null) return NotFound();
            await PopulateClientsDropdown(contract.ClientId);
            return View(contract);
        }

        // POST: /Contracts/Edit/5
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Contract contract)
        {
            if (id != contract.Id) return BadRequest();

            ModelState.Remove(nameof(Contract.SignedAgreement));

            if (contract.EndDate <= contract.StartDate)
                ModelState.AddModelError(nameof(Contract.EndDate), "End date must be after start date.");

            if (!ModelState.IsValid)
            {
                await PopulateClientsDropdown(contract.ClientId);
                return View(contract);
            }

            // Reload to preserve existing PDF paths if no new file uploaded
            var existing = await _db.Contracts.FindAsync(id);
            if (existing == null) return NotFound();

            existing.ClientId     = contract.ClientId;
            existing.StartDate    = contract.StartDate;
            existing.EndDate      = contract.EndDate;
            existing.Status       = contract.Status;
            existing.ServiceLevel = contract.ServiceLevel;

            if (contract.SignedAgreement != null && contract.SignedAgreement.Length > 0)
            {
                try
                {
                    var (path, name) = await _fileService.SavePdfAsync(contract.SignedAgreement, "contracts");
                    existing.SignedAgreementPath     = path;
                    existing.SignedAgreementFileName = name;
                }
                catch (InvalidOperationException ex)
                {
                    ModelState.AddModelError(nameof(Contract.SignedAgreement), ex.Message);
                    await PopulateClientsDropdown(contract.ClientId);
                    return View(contract);
                }
            }

            _db.Update(existing);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Contract updated.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Contracts/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            var contract = await _db.Contracts
                .Include(c => c.Client)
                .FirstOrDefaultAsync(c => c.Id == id);
            if (contract == null) return NotFound();
            return View(contract);
        }

        // POST: /Contracts/Delete/5
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var contract = await _db.Contracts.FindAsync(id);
            if (contract != null) { _db.Contracts.Remove(contract); await _db.SaveChangesAsync(); }
            TempData["Success"] = "Contract deleted.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Contracts/DownloadAgreement/5
        public async Task<IActionResult> DownloadAgreement(int id)
        {
            var contract = await _db.Contracts.FindAsync(id);
            if (contract == null || string.IsNullOrEmpty(contract.SignedAgreementPath))
                return NotFound("No signed agreement found for this contract.");

            var webRoot  = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().WebRootPath;
            var fullPath = Path.Combine(webRoot, contract.SignedAgreementPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));

            if (!System.IO.File.Exists(fullPath))
                return NotFound("File not found on server.");

            var bytes = await System.IO.File.ReadAllBytesAsync(fullPath);
            return File(bytes, "application/pdf", contract.SignedAgreementFileName ?? "agreement.pdf");
        }

        private async Task PopulateClientsDropdown(int? selectedId = null)
        {
            var clients = await _db.Clients.OrderBy(c => c.Name).ToListAsync();
            ViewBag.Clients = new SelectList(clients, "Id", "Name", selectedId);
        }
    }
}
