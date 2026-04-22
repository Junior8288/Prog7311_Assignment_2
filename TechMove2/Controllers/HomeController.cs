using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechMove2.Data;
using TechMove2.Models;

namespace TechMove2.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _db;
        public HomeController(AppDbContext db) => _db = db;

        public async Task<IActionResult> Index()
        {
            // Pass KPIs via ViewBag — no ViewModel needed
            ViewBag.TotalClients         = await _db.Clients.CountAsync();
            ViewBag.TotalContracts       = await _db.Contracts.CountAsync();
            ViewBag.ActiveContracts      = await _db.Contracts.CountAsync(c => c.Status == ContractStatus.Active);
            ViewBag.OpenServiceRequests  = await _db.ServiceRequests.CountAsync(sr => sr.Status == ServiceRequestStatus.Open);
            ViewBag.TotalRevenueZAR      = await _db.ServiceRequests.SumAsync(sr => (decimal?)sr.CostZAR) ?? 0m;

            ViewBag.RecentContracts = await _db.Contracts
                .Include(c => c.Client)
                .OrderByDescending(c => c.Id)
                .Take(5)
                .ToListAsync();

            ViewBag.RecentServiceRequests = await _db.ServiceRequests
                .Include(sr => sr.Contract)
                .ThenInclude(c => c!.Client)
                .OrderByDescending(sr => sr.CreatedOn)
                .Take(5)
                .ToListAsync();

            return View();
        }

        public IActionResult Error() => View();
    }
}
