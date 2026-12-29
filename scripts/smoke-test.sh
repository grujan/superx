#!/usr/bin/env bash
# Checks a running stack (docker compose -f compose.app.yaml up -d --wait) the way a user would,
# through nginx: the app loads, a customer orders, staff confirm it, the invoice PDF renders inside
# the container and the client gets an email. Used by CI; works in Git Bash too. Needs only curl.
set -euo pipefail

BASE_URL="${BASE_URL:-http://localhost:8080}"
MAILPIT_URL="${MAILPIT_URL:-http://localhost:8025}"
PASSWORD="Demo123!"

fail() { echo "FAIL: $*" >&2; exit 1; }
# The first "<name>":"<value>" in a JSON document, or nothing (enough here; no jq needed).
json_value() { grep -oE "\"$1\":\"[^\"]+\"" | head -n1 | cut -d'"' -f4 || true; }
sign_in() {
  curl -fsS "$BASE_URL/api/auth/login" -H "Content-Type: application/json" \
    -d "{\"email\":\"$1\",\"password\":\"$PASSWORD\"}" | json_value accessToken
}
emails() { curl -fsS "$MAILPIT_URL/api/v1/messages?limit=1" | grep -oE '"total":[0-9]+' | cut -d: -f2; }

echo "The web app loads"
curl -fsS "$BASE_URL/" | grep -q "<app-root" || fail "no Angular app at $BASE_URL"
curl -fsS "$BASE_URL/back-office/orders" | grep -q "<app-root" || fail "app routes do not fall back to index.html"

echo "A customer orders a book"
article=$(curl -fsS "$BASE_URL/api/articles?search=BOOK-CSHARP" | json_value id)
[ -n "$article" ] || fail "article BOOK-CSHARP not found"
customer=$(sign_in ana@example.com)
[ -n "$customer" ] || fail "the customer cannot sign in"
curl -fsS -H "Authorization: Bearer $customer" -H "Content-Type: application/json" \
  -d "{\"articleId\":\"$article\",\"quantity\":1}" "$BASE_URL/api/me/cart/items" > /dev/null
order=$(curl -fsS -H "Authorization: Bearer $customer" -X POST "$BASE_URL/api/me/cart/checkout" | json_value id)
[ -n "$order" ] || fail "checkout returned no order"

echo "Sales confirm it, and the client is emailed the invoice"
sales=$(sign_in sales@superx.example)
[ -n "$sales" ] || fail "staff cannot sign in"
before=$(emails)
invoice=$(curl -fsS -H "Authorization: Bearer $sales" -X POST "$BASE_URL/api/orders/$order/confirm" | json_value invoiceId)
[ -n "$invoice" ] || fail "confirming order $order returned no invoice"
[ "$(emails)" -gt "$before" ] || fail "no email arrived in Mailpit"

echo "The invoice PDF renders"
curl -fsS -H "Authorization: Bearer $sales" "$BASE_URL/api/invoices/$invoice/pdf" | head -c 4 | grep -q "%PDF" \
  || fail "invoice $invoice is not a PDF"

echo "Smoke test passed"
