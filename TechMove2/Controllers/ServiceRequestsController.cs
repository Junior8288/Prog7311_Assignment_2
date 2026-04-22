using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechMove2.Data;
using TechMove2.Models;
using TechMove2.Services;

namespace TechMove.Controllers
{
    public class ServiceRequestsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly ICurrencyService _currency;

        public ServiceRequestsController(AppDbContext db, ICurrencyService currency)
        {
            _db = db;
            _currency = currency;
        }

        // GET: /ServiceRequests
        public async Task<IActionResult> Index()
        {
            var requests = await _db.ServiceRequests
                .Include(sr => sr.Contract)
                .ThenInclude(c => c!.Client)
                .OrderByDescending(sr => sr.CreatedOn)
                .ToListAsync();
            return View(requests);
        }

        // GET: /ServiceRequests/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var sr = await _db.ServiceRequests
                .Include(s => s.Contract)
                .ThenInclude(c => c!.Client)
                .FirstOrDefaultAsync(s => s.Id == id);
            if (sr == null) return NotFound();
            return View(sr);
        }

        // GET: /ServiceRequests/Create?contractId=X
        public async Task<IActionResult> Create(int? contractId)
        {
            // Workflow guard
            if (contractId.HasValue)
            {
                var contract = await _db.Contracts.FindAsync(contractId.Value);
                if (contract != null && (contract.Status == ContractStatus.Expired || contract.Status == ContractStatus.OnHold))
                {
                    TempData["Error"] = $"Cannot create a Service Request for a contract that is '{contract.Status}'.";
                    return RedirectToAction("Details", "Contracts", new { id = contractId.Value });
                }
            }

            ViewBag.ExchangeRate = await _currency.GetUsdToZarRateAsync();
            await PopulateContractsDropdown(contractId);

            return View(new ServiceRequest { ContractId = contractId ?? 0 });
        }

        // POST: /ServiceRequests/Create
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ServiceRequest sr)
        {
            var rate = await _currency.GetUsdToZarRateAsync();

            // Remove fields computed server-side from validation
            ModelState.Remove(nameof(ServiceRequest.CostZAR));
            ModelState.Remove(nameof(ServiceRequest.ExchangeRateUsed));
            ModelState.Remove(nameof(ServiceRequest.CreatedOn));

            // Workflow guard
            var contract = await _db.Contracts.FindAsync(sr.ContractId);
            if (contract == null)
                ModelState.AddModelError("", "Contract not found.");
            else if (contract.Status == ContractStatus.Expired || contract.Status == ContractStatus.OnHold)
                ModelState.AddModelError("", $"Cannot create a Service Request for a '{contract.Status}' contract.");

            if (!ModelState.IsValid)
            {
                ViewBag.ExchangeRate = rate;
                await PopulateContractsDropdown(sr.ContractId);
                return View(sr);
            }

            sr.CostZAR         = _currency.ConvertUsdToZar(sr.CostUSD, rate);
            sr.ExchangeRateUsed = rate;
            sr.CreatedOn        = DateTime.UtcNow;

            _db.ServiceRequests.Add(sr);
            await _db.SaveChangesAsync();
            TempData["Success"] = $"Service Request created. ${sr.CostUSD:N2} = R{sr.CostZAR:N2} ZAR (rate: {rate:N4})";
            return RedirectToAction(nameof(Index));
        }

        // GET: /ServiceRequests/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var sr = await _db.ServiceRequests.FindAsync(id);
            if (sr == null) return NotFound();

            ViewBag.ExchangeRate = await _currency.GetUsdToZarRateAsync();
            await PopulateContractsDropdown(sr.ContractId);
            return View(sr);
        }

        // POST: /ServiceRequests/Edit/5
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, ServiceRequest sr)
        {
            if (id != sr.Id) return BadRequest();

            var rate = await _currency.GetUsdToZarRateAsync();

            ModelState.Remove(nameof(ServiceRequest.CostZAR));
            ModelState.Remove(nameof(ServiceRequest.ExchangeRateUsed));
            ModelState.Remove(nameof(ServiceRequest.CreatedOn));

            var contract = await _db.Contracts.FindAsync(sr.ContractId);
            if (contract != null && (contract.Status == ContractStatus.Expired || contract.Status == ContractStatus.OnHold))
                ModelState.AddModelError("", $"Cannot link a Service Request to a '{contract.Status}' contract.");

            if (!ModelState.IsValid)
            {
                ViewBag.ExchangeRate = rate;
                await PopulateContractsDropdown(sr.ContractId);
                return View(sr);
            }

            var existing = await _db.ServiceRequests.FindAsync(id);
            if (existing == null) return NotFound();

            existing.ContractId      = sr.ContractId;
            existing.Description     = sr.Description;
            existing.CostUSD         = sr.CostUSD;
            existing.CostZAR         = _currency.ConvertUsdToZar(sr.CostUSD, rate);
            existing.ExchangeRateUsed = rate;
            existing.Status          = sr.Status;

            _db.Update(existing);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Service Request updated.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /ServiceRequests/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            var sr = await _db.ServiceRequests
                .Include(s => s.Contract).ThenInclude(c => c!.Client)
                .FirstOrDefaultAsync(s => s.Id == id);
            if (sr == null) return NotFound();
            return View(sr);
        }

        // POST: /ServiceRequests/Delete/5
        [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var sr = await _db.ServiceRequests.FindAsync(id);
            if (sr != null) { _db.ServiceRequests.Remove(sr); await _db.SaveChangesAsync(); }
            TempData["Success"] = "Service Request deleted.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /ServiceRequests/GetRate — AJAX endpoint
        [HttpGet]
        public async Task<IActionResult> GetRate()
        {
            var rate = await _currency.GetUsdToZarRateAsync();
            return Json(new { rate, formatted = rate.ToString("F4") });
        }

        private async Task PopulateContractsDropdown(int? selectedId = null)
        {
            var contracts = await _db.Contracts
                .Include(c => c.Client)
                .Where(c => c.Status != ContractStatus.Expired && c.Status != ContractStatus.OnHold)
                .OrderBy(c => c.Client!.Name)
                .ToListAsync();

            ViewBag.Contracts = new SelectList(
                contracts.Select(c => new { c.Id, Display = $"{c.Client!.Name} — {c.ServiceLevel} [{c.Status}]" }),
                "Id", "Display", selectedId);
        }
    }
}
