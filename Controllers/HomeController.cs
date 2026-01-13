using Microsoft.AspNetCore.Mvc;
using PMSAI.WEB.Services;
using System.Threading.Tasks;

namespace PMSAI.WEB.Controllers
{
    public class HomeController : Controller
    {
        private readonly IPMSAIService _pmsaiService;
        private readonly DatabaseService _dbService;

        public HomeController(IPMSAIService pmsaiService, DatabaseService dbService)
        {
            _pmsaiService = pmsaiService;
            _dbService = dbService;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.IsConnected = await _dbService.TestConnectionAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> AskQuestion([FromBody] QuestionRequest request)
        {
            if (string.IsNullOrEmpty(request?.Question))
            {
                return Json(new { success = false, message = "Question is required" });
            }

            try
            {
                var response = await _pmsaiService.ProcessQueryAsync(request.Question);
                return Json(new { success = true, response = response });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = $"Error: {ex.Message}" });
            }
        }

        [HttpGet]
        public async Task<IActionResult> TestConnection()
        {
            var isConnected = await _dbService.TestConnectionAsync();
            return Json(new { connected = isConnected });
        }
    }

    public class QuestionRequest
    {
        public string Question { get; set; }
    }
}