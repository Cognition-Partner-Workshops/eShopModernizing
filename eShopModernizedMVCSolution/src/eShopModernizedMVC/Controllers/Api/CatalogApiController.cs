using Microsoft.AspNetCore.Mvc;

namespace eShopModernizedMVC.Controllers.Api
{
    [Route("api")]
    public class CatalogApiController : Controller
    {
        [HttpGet]
        public ActionResult Index()
        {
            return Json(new { Message = "Hello World!" });
        }
    }
}
