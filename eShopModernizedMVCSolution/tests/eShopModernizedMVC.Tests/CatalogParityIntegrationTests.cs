using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace eShopModernizedMVC.Tests
{
    [TestClass]
    public class CatalogParityIntegrationTests
    {
        private WebApplicationFactory<Program> _factory;
        private HttpClient _client;

        [TestInitialize]
        public void Setup()
        {
            _factory = new WebApplicationFactory<Program>();
            _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true
            });
        }

        [TestCleanup]
        public void Cleanup()
        {
            _client?.Dispose();
            _factory?.Dispose();
        }

        [TestMethod]
        public async Task HomePage_RendersCatalogIndexWithExpectedProductsAndPagination()
        {
            var response = await _client.GetAsync("/");
            var html = await response.Content.ReadAsStringAsync();

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            StringAssert.Contains(html, "Index - Catalog manager (MVC)");
            StringAssert.Contains(html, ".NET Bot Black Hoodie");
            StringAssert.Contains(html, "$19.50");
            StringAssert.Contains(html, "Showing 10 of 12 products - Page 1 - 2");
            StringAssert.Contains(html, "/items/1/pic");
            StringAssert.Contains(html, Environment.MachineName);
        }

        [TestMethod]
        public async Task CatalogIndex_SecondPage_ReturnsRemainingTwoItems()
        {
            var response = await _client.GetAsync("/Catalog/Index?pageSize=10&pageIndex=1");
            var html = await response.Content.ReadAsStringAsync();

            Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
            StringAssert.Contains(html, "Cup&lt;T&gt; Sheet");
            StringAssert.Contains(html, "Prism White TShirt");
            StringAssert.Contains(html, "Showing 10 of 12 products - Page 2 - 2");
        }

        [TestMethod]
        public async Task CatalogDetails_ExistingMissingAndNullId_MatchLegacyStatusCodes()
        {
            var okResponse = await _client.GetAsync("/Catalog/Details/1");
            var html = await okResponse.Content.ReadAsStringAsync();
            Assert.AreEqual(HttpStatusCode.OK, okResponse.StatusCode);
            StringAssert.Contains(html, ".NET Bot Black Hoodie");
            StringAssert.Contains(html, ".NET");
            StringAssert.Contains(html, "T-Shirt");

            var badReq = await _client.GetAsync("/Catalog/Details");
            Assert.AreEqual(HttpStatusCode.BadRequest, badReq.StatusCode);

            var notFound = await _client.GetAsync("/Catalog/Details/999");
            Assert.AreEqual(HttpStatusCode.NotFound, notFound.StatusCode);
        }

        [TestMethod]
        public async Task FullCrudLifecycle_CreateDetailsEditDelete_WorksWithAntiForgery()
        {
            // 1. GET Create form & extract AntiForgeryToken
            var createGet = await _client.GetAsync("/Catalog/Create");
            Assert.AreEqual(HttpStatusCode.OK, createGet.StatusCode);
            var createToken = ExtractAntiForgeryToken(await createGet.Content.ReadAsStringAsync());

            // 2. POST Create new item
            var createForm = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = createToken,
                ["Name"] = "Linux Container Hoodie",
                ["Description"] = "Parity verified item",
                ["CatalogBrandId"] = "2",
                ["CatalogTypeId"] = "2",
                ["Price"] = "42.50",
                ["PictureFileName"] = "dummy.png",
                ["AvailableStock"] = "25",
                ["RestockThreshold"] = "5",
                ["MaxStockThreshold"] = "100"
            });
            var createPost = await _client.PostAsync("/Catalog/Create", createForm);
            Assert.AreEqual(HttpStatusCode.Redirect, createPost.StatusCode);

            // 3. Verify item 13 appears on Details
            var details = await _client.GetAsync("/Catalog/Details/13");
            Assert.AreEqual(HttpStatusCode.OK, details.StatusCode);
            var detailsHtml = await details.Content.ReadAsStringAsync();
            StringAssert.Contains(detailsHtml, "Linux Container Hoodie");
            StringAssert.Contains(detailsHtml, "$42.50");

            // 4. GET Edit form & POST update
            var editGet = await _client.GetAsync("/Catalog/Edit/13");
            Assert.AreEqual(HttpStatusCode.OK, editGet.StatusCode);
            var editToken = ExtractAntiForgeryToken(await editGet.Content.ReadAsStringAsync());

            var editForm = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = editToken,
                ["Id"] = "13",
                ["Name"] = "Linux Container Hoodie v2",
                ["Description"] = "Updated parity item",
                ["CatalogBrandId"] = "1",
                ["CatalogTypeId"] = "1",
                ["Price"] = "49.99",
                ["PictureFileName"] = "dummy.png",
                ["AvailableStock"] = "30",
                ["RestockThreshold"] = "5",
                ["MaxStockThreshold"] = "100"
            });
            var editPost = await _client.PostAsync("/Catalog/Edit/13", editForm);
            Assert.AreEqual(HttpStatusCode.Redirect, editPost.StatusCode);

            var editedDetails = await _client.GetAsync("/Catalog/Details/13");
            StringAssert.Contains(await editedDetails.Content.ReadAsStringAsync(), "Linux Container Hoodie v2");

            // 5. GET Delete & POST DeleteConfirmed
            var deleteGet = await _client.GetAsync("/Catalog/Delete/13");
            Assert.AreEqual(HttpStatusCode.OK, deleteGet.StatusCode);
            var deleteToken = ExtractAntiForgeryToken(await deleteGet.Content.ReadAsStringAsync());

            var deleteForm = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = deleteToken
            });
            var deletePost = await _client.PostAsync("/Catalog/Delete/13", deleteForm);
            Assert.AreEqual(HttpStatusCode.Redirect, deletePost.StatusCode);

            // 6. Confirm deleted item returns 404
            var afterDelete = await _client.GetAsync("/Catalog/Details/13");
            Assert.AreEqual(HttpStatusCode.NotFound, afterDelete.StatusCode);
        }

        [TestMethod]
        public async Task PicEndpoint_ServesPngImageAndHandlesInvalidIds()
        {
            var picResponse = await _client.GetAsync("/items/1/pic");
            Assert.AreEqual(HttpStatusCode.OK, picResponse.StatusCode);
            Assert.AreEqual("image/png", picResponse.Content.Headers.ContentType?.MediaType);
            var bytes = await picResponse.Content.ReadAsByteArrayAsync();
            Assert.IsTrue(bytes.Length > 100);

            var badPic = await _client.GetAsync("/items/0/pic");
            Assert.AreEqual(HttpStatusCode.BadRequest, badPic.StatusCode);

            var missingPic = await _client.GetAsync("/items/999/pic");
            Assert.AreEqual(HttpStatusCode.NotFound, missingPic.StatusCode);
        }

        [TestMethod]
        public async Task ApiEndpoints_PreserveLegacyRoutesAndJsonContracts()
        {
            // GET /api
            var apiResp = await _client.GetAsync("/api");
            Assert.AreEqual(HttpStatusCode.OK, apiResp.StatusCode);
            var apiJson = await apiResp.Content.ReadAsStringAsync();
            StringAssert.Contains(apiJson, "\"Message\":\"Hello World!\"");

            // GET /api/brands
            var brandsResp = await _client.GetAsync("/api/brands");
            Assert.AreEqual(HttpStatusCode.OK, brandsResp.StatusCode);
            var brandsJson = await brandsResp.Content.ReadAsStringAsync();
            using var brandsDoc = JsonDocument.Parse(brandsJson);
            Assert.AreEqual(5, brandsDoc.RootElement.GetArrayLength());
            Assert.AreEqual("Azure", brandsDoc.RootElement[0].GetProperty("Brand").GetString());

            // GET /api/brands/2 and 404
            var brand2 = await _client.GetAsync("/api/brands/2");
            Assert.AreEqual(HttpStatusCode.OK, brand2.StatusCode);
            StringAssert.Contains(await brand2.Content.ReadAsStringAsync(), "\".NET\"");

            var brandMissing = await _client.GetAsync("/api/brands/999");
            Assert.AreEqual(HttpStatusCode.NotFound, brandMissing.StatusCode);

            // DELETE /api/brands/1 and 404
            var delOk = await _client.DeleteAsync("/api/brands/1");
            Assert.AreEqual(HttpStatusCode.OK, delOk.StatusCode);

            var delMissing = await _client.DeleteAsync("/api/brands/999");
            Assert.AreEqual(HttpStatusCode.NotFound, delMissing.StatusCode);

            // GET /api/files
            var filesResp = await _client.GetAsync("/api/files");
            Assert.AreEqual(HttpStatusCode.OK, filesResp.StatusCode);
            var filesJson = await filesResp.Content.ReadAsStringAsync();
            using var filesDoc = JsonDocument.Parse(filesJson);
            Assert.AreEqual(5, filesDoc.RootElement.GetArrayLength());
        }

        [TestMethod]
        public async Task StaticAssetsAndHealthEndpoint_ServeCleanlyOnLinux()
        {
            var assets = new[]
            {
                "/css/bootstrap.css",
                "/css/custom.css",
                "/css/base.css",
                "/css/Site.css",
                "/images/brand.png",
                "/images/brand_dark.png",
                "/images/main_banner.png",
                "/images/main_footer_text.png",
                "/js/jquery-3.3.1.js",
                "/js/bootstrap.js",
                "/health"
            };

            foreach (var asset in assets)
            {
                var resp = await _client.GetAsync(asset);
                Assert.AreEqual(HttpStatusCode.OK, resp.StatusCode, $"Failed to fetch {asset}");
            }
        }

        private static string ExtractAntiForgeryToken(string html)
        {
            var match = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
            Assert.IsTrue(match.Success, "AntiForgeryToken not found in HTML form");
            return match.Groups[1].Value;
        }
    }
}
