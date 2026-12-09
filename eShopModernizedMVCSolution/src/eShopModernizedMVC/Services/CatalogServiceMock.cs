using System.Collections.Generic;
using System.Linq;
using eShopModernizedMVC.Models;
using eShopModernizedMVC.Models.Infrastructure;
using eShopModernizedMVC.ViewModel;

namespace eShopModernizedMVC.Services
{
    public class CatalogServiceMock : ICatalogService
    {
        private readonly List<CatalogItem> _catalogItems;
        private readonly object _lock = new object();

        public CatalogServiceMock()
        {
            _catalogItems = ComposeCatalogItems(new List<CatalogItem>(PreconfiguredData.GetPreconfiguredCatalogItems()));
        }

        public PaginatedItemsViewModel<CatalogItem> GetCatalogItemsPaginated(int pageSize = 10, int pageIndex = 0)
        {
            lock (_lock)
            {
                var items = ComposeCatalogItems(_catalogItems);

                var itemsOnPage = items
                    .OrderBy(c => c.Id)
                    .Skip(pageSize * pageIndex)
                    .Take(pageSize)
                    .ToList();

                return new PaginatedItemsViewModel<CatalogItem>(
                    pageIndex, pageSize, items.Count, itemsOnPage);
            }
        }

        public CatalogItem FindCatalogItem(int id)
        {
            lock (_lock)
            {
                var item = _catalogItems.FirstOrDefault(x => x.Id == id);
                if (item != null)
                {
                    PopulateRelations(item);
                }
                return item;
            }
        }

        public IEnumerable<CatalogType> GetCatalogTypes()
        {
            return PreconfiguredData.GetPreconfiguredCatalogTypes();
        }

        public IEnumerable<CatalogBrand> GetCatalogBrands()
        {
            return PreconfiguredData.GetPreconfiguredCatalogBrands();
        }

        public void CreateCatalogItem(CatalogItem catalogItem)
        {
            lock (_lock)
            {
                var maxId = _catalogItems.Count > 0 ? _catalogItems.Max(i => i.Id) : 0;
                catalogItem.Id = ++maxId;
                PopulateRelations(catalogItem);
                _catalogItems.Add(catalogItem);
            }
        }

        public void UpdateCatalogItem(CatalogItem modifiedItem)
        {
            lock (_lock)
            {
                var originalItem = _catalogItems.FirstOrDefault(x => x.Id == modifiedItem.Id);
                if (originalItem != null)
                {
                    PopulateRelations(modifiedItem);
                    _catalogItems[_catalogItems.IndexOf(originalItem)] = modifiedItem;
                }
            }
        }

        public void RemoveCatalogItem(CatalogItem catalogItem)
        {
            lock (_lock)
            {
                if (catalogItem == null)
                {
                    return;
                }

                var existing = _catalogItems.FirstOrDefault(x => x.Id == catalogItem.Id);
                if (existing != null)
                {
                    _catalogItems.Remove(existing);
                }
            }
        }

        public void Dispose()
        {
        }

        private static List<CatalogItem> ComposeCatalogItems(List<CatalogItem> items)
        {
            var catalogTypes = PreconfiguredData.GetPreconfiguredCatalogTypes().ToList();
            var catalogBrands = PreconfiguredData.GetPreconfiguredCatalogBrands().ToList();
            foreach (var item in items)
            {
                item.CatalogBrand = catalogBrands.FirstOrDefault(b => b.Id == item.CatalogBrandId);
                item.CatalogType = catalogTypes.FirstOrDefault(t => t.Id == item.CatalogTypeId);
            }

            return items;
        }

        private static void PopulateRelations(CatalogItem item)
        {
            item.CatalogBrand = PreconfiguredData.GetPreconfiguredCatalogBrands()
                .FirstOrDefault(b => b.Id == item.CatalogBrandId);
            item.CatalogType = PreconfiguredData.GetPreconfiguredCatalogTypes()
                .FirstOrDefault(t => t.Id == item.CatalogTypeId);
        }
    }
}
