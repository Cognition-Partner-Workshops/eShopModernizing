using System.Collections.Generic;
using System.Linq;
using eShopModernizedMVC.Models;
using eShopModernizedMVC.ViewModel;
using Microsoft.EntityFrameworkCore;

namespace eShopModernizedMVC.Services
{
    public class CatalogService : ICatalogService
    {
        private readonly CatalogDBContext _db;

        public CatalogService(CatalogDBContext db)
        {
            _db = db;
        }

        public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize, int pageIndex)
        {
            var totalItems = _db.CatalogItems.LongCount();

            var itemsOnPage = _db.CatalogItems
                .Include(c => c.CatalogBrand)
                .Include(c => c.CatalogType)
                .OrderBy(c => c.Id)
                .Skip(pageSize * pageIndex)
                .Take(pageSize)
                .ToList();

            return new PaginatedItemsViewModel<CatalogItem>(
                pageIndex, pageSize, totalItems, itemsOnPage);
        }

        public CatalogItem FindCatalogItem(int id)
        {
            return _db.CatalogItems
                .Include(c => c.CatalogBrand)
                .Include(c => c.CatalogType)
                .FirstOrDefault(ci => ci.Id == id);
        }

        public IEnumerable<CatalogType> GetCatalogTypes()
        {
            return _db.CatalogTypes.ToList();
        }

        public IEnumerable<CatalogBrand> GetCatalogBrands()
        {
            return _db.CatalogBrands.ToList();
        }

        public void CreateCatalogItem(CatalogItem catalogItem)
        {
            _db.CatalogItems.Add(catalogItem);
            _db.SaveChanges();
        }

        public void UpdateCatalogItem(CatalogItem catalogItem)
        {
            _db.Entry(catalogItem).State = EntityState.Modified;
            _db.SaveChanges();
        }

        public void RemoveCatalogItem(CatalogItem catalogItem)
        {
            _db.CatalogItems.Remove(catalogItem);
            _db.SaveChanges();
        }

        public void Dispose()
        {
            _db.Dispose();
        }
    }
}
