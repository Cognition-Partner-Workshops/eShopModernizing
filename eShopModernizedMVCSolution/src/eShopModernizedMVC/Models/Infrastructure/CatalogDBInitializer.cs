using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace eShopModernizedMVC.Models.Infrastructure
{
    public class CatalogDBInitializer
    {
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<CatalogDBInitializer> _logger;
        private readonly bool _useCustomizationData;

        public CatalogDBInitializer(
            IWebHostEnvironment env,
            IConfiguration configuration,
            ILogger<CatalogDBInitializer> logger)
        {
            _env = env;
            _logger = logger;
            _useCustomizationData = configuration.GetValue<bool>("UseCustomizationData");
        }

        public void Seed(CatalogDBContext context)
        {
            context.Database.EnsureCreated();

            if (!context.CatalogTypes.Any())
            {
                var types = _useCustomizationData
                    ? GetCatalogTypesFromFile()
                    : PreconfiguredData.GetPreconfiguredCatalogTypes().Select(t => new CatalogType { Type = t.Type });

                context.CatalogTypes.AddRange(types);
                context.SaveChanges();
            }

            if (!context.CatalogBrands.Any())
            {
                var brands = _useCustomizationData
                    ? GetCatalogBrandsFromFile()
                    : PreconfiguredData.GetPreconfiguredCatalogBrands().Select(b => new CatalogBrand { Brand = b.Brand });

                context.CatalogBrands.AddRange(brands);
                context.SaveChanges();
            }

            if (!context.CatalogItems.Any())
            {
                var items = _useCustomizationData
                    ? GetCatalogItemsFromFile(context)
                    : PreconfiguredData.GetPreconfiguredCatalogItems().Select(i => new CatalogItem
                    {
                        CatalogTypeId = i.CatalogTypeId,
                        CatalogBrandId = i.CatalogBrandId,
                        AvailableStock = i.AvailableStock,
                        Description = i.Description,
                        Name = i.Name,
                        Price = i.Price,
                        PictureFileName = i.PictureFileName,
                        RestockThreshold = i.RestockThreshold,
                        MaxStockThreshold = i.MaxStockThreshold,
                        OnReorder = i.OnReorder
                    });

                context.CatalogItems.AddRange(items);
                context.SaveChanges();
            }

            AddCatalogItemPictures();
            _logger.LogInformation("Catalog database seeded successfully.");
        }

        private IEnumerable<CatalogType> GetCatalogTypesFromFile()
        {
            string csvFile = Path.Combine(_env.ContentRootPath, "Setup", "CatalogTypes.csv");
            if (!File.Exists(csvFile))
            {
                return PreconfiguredData.GetPreconfiguredCatalogTypes().Select(t => new CatalogType { Type = t.Type });
            }

            GetHeaders(csvFile, new[] { "catalogtype" });
            return File.ReadAllLines(csvFile)
                .Skip(1)
                .Select(CreateCatalogType)
                .Where(x => x != null);
        }

        private static CatalogType CreateCatalogType(string type)
        {
            type = type.Trim('"').Trim();
            if (string.IsNullOrEmpty(type))
            {
                throw new InvalidOperationException("Catalog Type Name is empty");
            }

            return new CatalogType { Type = type };
        }

        private IEnumerable<CatalogBrand> GetCatalogBrandsFromFile()
        {
            string csvFile = Path.Combine(_env.ContentRootPath, "Setup", "CatalogBrands.csv");
            if (!File.Exists(csvFile))
            {
                return PreconfiguredData.GetPreconfiguredCatalogBrands().Select(b => new CatalogBrand { Brand = b.Brand });
            }

            GetHeaders(csvFile, new[] { "catalogbrand" });
            return File.ReadAllLines(csvFile)
                .Skip(1)
                .Select(CreateCatalogBrand)
                .Where(x => x != null);
        }

        private static CatalogBrand CreateCatalogBrand(string brand)
        {
            brand = brand.Trim('"').Trim();
            if (string.IsNullOrEmpty(brand))
            {
                throw new InvalidOperationException("Catalog Brand Name is empty");
            }

            return new CatalogBrand { Brand = brand };
        }

        private IEnumerable<CatalogItem> GetCatalogItemsFromFile(CatalogDBContext context)
        {
            string csvFile = Path.Combine(_env.ContentRootPath, "Setup", "CatalogItems.csv");
            if (!File.Exists(csvFile))
            {
                return PreconfiguredData.GetPreconfiguredCatalogItems();
            }

            string[] requiredHeaders = { "catalogtypename", "catalogbrandname", "description", "name", "price", "picturefilename" };
            string[] optionalHeaders = { "availablestock", "restockthreshold", "maxstockthreshold", "onreorder" };
            string[] csvHeaders = GetHeaders(csvFile, requiredHeaders, optionalHeaders);

            var typeLookup = context.CatalogTypes.ToDictionary(ct => ct.Type, ct => ct.Id);
            var brandLookup = context.CatalogBrands.ToDictionary(cb => cb.Brand, cb => cb.Id);

            return File.ReadAllLines(csvFile)
                .Skip(1)
                .Select(row => Regex.Split(row, ",(?=(?:[^\"]*\"[^\"]*\")*[^\"]*$)"))
                .Select(col => CreateCatalogItem(col, csvHeaders, typeLookup, brandLookup))
                .Where(x => x != null);
        }

        private static CatalogItem CreateCatalogItem(
            string[] column,
            string[] headers,
            Dictionary<string, int> typeLookup,
            Dictionary<string, int> brandLookup)
        {
            if (column.Length != headers.Length)
            {
                throw new InvalidOperationException($"Column count '{column.Length}' does not match headers count '{headers.Length}'");
            }

            string typeName = column[Array.IndexOf(headers, "catalogtypename")].Trim('"').Trim();
            if (!typeLookup.TryGetValue(typeName, out int typeId))
            {
                throw new InvalidOperationException($"type={typeName} does not exist in catalogTypes");
            }

            string brandName = column[Array.IndexOf(headers, "catalogbrandname")].Trim('"').Trim();
            if (!brandLookup.TryGetValue(brandName, out int brandId))
            {
                throw new InvalidOperationException($"brand={brandName} does not exist in catalogBrands");
            }

            string priceString = column[Array.IndexOf(headers, "price")].Trim('"').Trim();
            if (!decimal.TryParse(priceString, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal price))
            {
                throw new InvalidOperationException($"price={priceString} is not a valid decimal number");
            }

            var item = new CatalogItem
            {
                CatalogTypeId = typeId,
                CatalogBrandId = brandId,
                Description = column[Array.IndexOf(headers, "description")].Trim('"').Trim(),
                Name = column[Array.IndexOf(headers, "name")].Trim('"').Trim(),
                Price = price,
                PictureFileName = column[Array.IndexOf(headers, "picturefilename")].Trim('"').Trim()
            };

            int stockIdx = Array.IndexOf(headers, "availablestock");
            if (stockIdx != -1 && int.TryParse(column[stockIdx].Trim('"').Trim(), out int stock))
            {
                item.AvailableStock = stock;
            }

            int restockIdx = Array.IndexOf(headers, "restockthreshold");
            if (restockIdx != -1 && int.TryParse(column[restockIdx].Trim('"').Trim(), out int restock))
            {
                item.RestockThreshold = restock;
            }

            int maxStockIdx = Array.IndexOf(headers, "maxstockthreshold");
            if (maxStockIdx != -1 && int.TryParse(column[maxStockIdx].Trim('"').Trim(), out int maxStock))
            {
                item.MaxStockThreshold = maxStock;
            }

            int reorderIdx = Array.IndexOf(headers, "onreorder");
            if (reorderIdx != -1 && bool.TryParse(column[reorderIdx].Trim('"').Trim(), out bool onReorder))
            {
                item.OnReorder = onReorder;
            }

            return item;
        }

        private static string[] GetHeaders(string csvFile, string[] requiredHeaders, string[] optionalHeaders = null)
        {
            string[] csvHeaders = File.ReadLines(csvFile).First().ToLowerInvariant().Split(',');

            if (csvHeaders.Length < requiredHeaders.Length)
            {
                throw new InvalidOperationException($"Required header count '{requiredHeaders.Length}' is bigger than CSV header count '{csvHeaders.Length}'");
            }

            if (optionalHeaders != null && csvHeaders.Length > requiredHeaders.Length + optionalHeaders.Length)
            {
                throw new InvalidOperationException($"CSV header count '{csvHeaders.Length}' exceeds allowed headers");
            }

            foreach (var requiredHeader in requiredHeaders)
            {
                if (!csvHeaders.Contains(requiredHeader.ToLowerInvariant()))
                {
                    throw new InvalidOperationException($"CSV does not contain required header '{requiredHeader}'");
                }
            }

            return csvHeaders;
        }

        private void AddCatalogItemPictures()
        {
            if (!_useCustomizationData)
            {
                return;
            }

            var picsDir = Path.Combine(_env.WebRootPath, "Pics");
            if (!Directory.Exists(picsDir))
            {
                Directory.CreateDirectory(picsDir);
            }

            var zipFile = Path.Combine(_env.ContentRootPath, "Setup", "CatalogItems.zip");
            if (File.Exists(zipFile))
            {
                foreach (var file in new DirectoryInfo(picsDir).GetFiles())
                {
                    file.Delete();
                }

                ZipFile.ExtractToDirectory(zipFile, picsDir);
            }
        }
    }
}
