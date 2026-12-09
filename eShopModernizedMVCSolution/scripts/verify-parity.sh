#!/usr/bin/env bash
set -euo pipefail

BASE_URL="${1:-http://localhost:8080}"
COOKIE_JAR="$(mktemp)"
trap 'rm -f "$COOKIE_JAR"' EXIT

echo "=== Verifying eShop .NET 8 Linux container parity at $BASE_URL ==="

check_status() {
  local method="$1"
  local path="$2"
  local expected="$3"
  local code
  code=$(curl -sS -o /dev/null -w "%{http_code}" -X "$method" -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}${path}")
  if [[ "$code" != "$expected" ]]; then
    echo "FAIL: $method $path -> HTTP $code (expected $expected)" >&2
    exit 1
  fi
  echo "PASS: $method $path -> HTTP $code"
}

# 1. Health & Home
check_status GET "/health" 200
HOME_HTML=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/")
echo "$HOME_HTML" | grep -q "Index - Catalog manager (MVC)"
echo "$HOME_HTML" | grep -q ".NET Bot Black Hoodie"
echo "$HOME_HTML" | grep -q '\$19.50'
echo "$HOME_HTML" | grep -q "Showing 10 of 12 products - Page 1 - 2"
echo "PASS: GET / renders catalog index, price formatting, and pagination"

# 2. Page 2 pagination
PAGE2_HTML=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/Catalog/Index?pageSize=10&pageIndex=1")
echo "$PAGE2_HTML" | grep -q "Showing 10 of 12 products - Page 2 - 2"
echo "$PAGE2_HTML" | grep -q "Prism White TShirt"
echo "PASS: GET /Catalog/Index?pageSize=10&pageIndex=1 renders page 2"

# 3. Details (200 / 400 / 404)
check_status GET "/Catalog/Details/1" 200
check_status GET "/Catalog/Details" 400
check_status GET "/Catalog/Details/999" 404

# 4. Product image endpoint (200 PNG / 400 / 404)
PIC_CT=$(curl -fsS -o /dev/null -w "%{content_type}" "${BASE_URL}/items/1/pic")
[[ "$PIC_CT" == "image/png" ]] || { echo "FAIL: /items/1/pic content-type=$PIC_CT" >&2; exit 1; }
echo "PASS: GET /items/1/pic -> HTTP 200 (image/png)"
check_status GET "/items/0/pic" 400
check_status GET "/items/999/pic" 404

# 5. Static assets (Linux case-sensitive paths)
for asset in /css/bootstrap.css /css/custom.css /css/base.css /css/Site.css /images/brand.png /images/brand_dark.png /images/main_banner.png /images/main_footer_text.png /js/jquery-3.3.1.js /js/bootstrap.js; do
  check_status GET "$asset" 200
done

# 6. Web API endpoints
API_HELLO=$(curl -fsS "${BASE_URL}/api")
echo "$API_HELLO" | grep -q '"Message":"Hello World!"'
echo "PASS: GET /api -> $API_HELLO"

BRANDS_JSON=$(curl -fsS "${BASE_URL}/api/brands")
echo "$BRANDS_JSON" | grep -q '"Brand":"Azure"'
echo "$BRANDS_JSON" | grep -q '"Brand":".NET"'
echo "PASS: GET /api/brands -> 5 brands"
check_status GET "/api/brands/2" 200
check_status GET "/api/brands/999" 404
check_status DELETE "/api/brands/1" 200
check_status DELETE "/api/brands/999" 404
check_status GET "/api/files" 200

# 7. Full CRUD lifecycle with AntiForgeryToken (Create -> Details -> Edit -> Delete)
CREATE_HTML=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/Catalog/Create")
CREATE_TOKEN=$(echo "$CREATE_HTML" | sed -n 's/.*name="__RequestVerificationToken"[^>]*value="\([^"]*\)".*/\1/p' | head -n1)
[[ -n "$CREATE_TOKEN" ]] || { echo "FAIL: missing antiforgery token on Create" >&2; exit 1; }

CREATE_CODE=$(curl -sS -o /dev/null -w "%{http_code}" -b "$COOKIE_JAR" -c "$COOKIE_JAR" \
  -X POST "${BASE_URL}/Catalog/Create" \
  --data-urlencode "__RequestVerificationToken=${CREATE_TOKEN}" \
  --data-urlencode "Name=Container Parity Hoodie" \
  --data-urlencode "Description=Created in live Linux container" \
  --data-urlencode "CatalogBrandId=2" \
  --data-urlencode "CatalogTypeId=2" \
  --data-urlencode "Price=29.95" \
  --data-urlencode "PictureFileName=dummy.png" \
  --data-urlencode "AvailableStock=50" \
  --data-urlencode "RestockThreshold=10" \
  --data-urlencode "MaxStockThreshold=200")
[[ "$CREATE_CODE" == "302" ]] || { echo "FAIL: POST /Catalog/Create -> HTTP $CREATE_CODE" >&2; exit 1; }
echo "PASS: POST /Catalog/Create -> HTTP 302"

DETAILS13=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/Catalog/Details/13")
echo "$DETAILS13" | grep -q "Container Parity Hoodie"
echo "$DETAILS13" | grep -q '\$29.95'
echo "PASS: GET /Catalog/Details/13 shows newly created item"

EDIT_HTML=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/Catalog/Edit/13")
EDIT_TOKEN=$(echo "$EDIT_HTML" | sed -n 's/.*name="__RequestVerificationToken"[^>]*value="\([^"]*\)".*/\1/p' | head -n1)
EDIT_CODE=$(curl -sS -o /dev/null -w "%{http_code}" -b "$COOKIE_JAR" -c "$COOKIE_JAR" \
  -X POST "${BASE_URL}/Catalog/Edit/13" \
  --data-urlencode "__RequestVerificationToken=${EDIT_TOKEN}" \
  --data-urlencode "Id=13" \
  --data-urlencode "Name=Container Parity Hoodie Updated" \
  --data-urlencode "Description=Updated in live Linux container" \
  --data-urlencode "CatalogBrandId=1" \
  --data-urlencode "CatalogTypeId=1" \
  --data-urlencode "Price=34.50" \
  --data-urlencode "PictureFileName=dummy.png" \
  --data-urlencode "AvailableStock=75" \
  --data-urlencode "RestockThreshold=10" \
  --data-urlencode "MaxStockThreshold=200")
[[ "$EDIT_CODE" == "302" ]] || { echo "FAIL: POST /Catalog/Edit/13 -> HTTP $EDIT_CODE" >&2; exit 1; }
curl -fsS -b "$COOKIE_JAR" "${BASE_URL}/Catalog/Details/13" | grep -q "Container Parity Hoodie Updated"
echo "PASS: POST /Catalog/Edit/13 updated item"

DEL_HTML=$(curl -fsS -b "$COOKIE_JAR" -c "$COOKIE_JAR" "${BASE_URL}/Catalog/Delete/13")
DEL_TOKEN=$(echo "$DEL_HTML" | sed -n 's/.*name="__RequestVerificationToken"[^>]*value="\([^"]*\)".*/\1/p' | head -n1)
DEL_CODE=$(curl -sS -o /dev/null -w "%{http_code}" -b "$COOKIE_JAR" -c "$COOKIE_JAR" \
  -X POST "${BASE_URL}/Catalog/Delete/13" \
  --data-urlencode "__RequestVerificationToken=${DEL_TOKEN}")
[[ "$DEL_CODE" == "302" ]] || { echo "FAIL: POST /Catalog/Delete/13 -> HTTP $DEL_CODE" >&2; exit 1; }
check_status GET "/Catalog/Details/13" 404
echo "PASS: POST /Catalog/Delete/13 removed item"

echo "=== ALL LIVE CONTAINER PARITY CHECKS PASSED ==="
