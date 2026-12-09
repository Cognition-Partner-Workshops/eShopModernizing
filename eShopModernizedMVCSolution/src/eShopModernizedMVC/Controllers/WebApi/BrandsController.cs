using System.Collections.Generic;
using System.Linq;
using eShopModernizedMVC.Models;
using eShopModernizedMVC.Services;
using Microsoft.AspNetCore.Mvc;

namespace eShopModernizedMVC.Controllers.WebApi
{
    [ApiController]
    [Route("api/[controller]")]
    public class BrandsController : ControllerBase
    {
        private readonly ICatalogService _service;

        public BrandsController(ICatalogService service)
        {
            _service = service;
        }

        // GET api/brands
        [HttpGet]
        public IEnumerable<CatalogBrand> Get()
        {
            return _service.GetCatalogBrands();
        }

        // GET api/brands/5
        [HttpGet("{id:int}")]
        public ActionResult<CatalogBrand> Get(int id)
        {
            var brand = _service.GetCatalogBrands().FirstOrDefault(x => x.Id == id);
            if (brand == null)
            {
                return NotFound();
            }

            return Ok(brand);
        }

        // DELETE api/brands/5
        [HttpDelete("{id:int}")]
        public IActionResult Delete(int id)
        {
            var brandToDelete = _service.GetCatalogBrands().FirstOrDefault(x => x.Id == id);
            if (brandToDelete == null)
            {
                return NotFound();
            }

            // demo only - don't actually delete
            return Ok();
        }
    }
}
