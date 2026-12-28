// 50 stoklu ürüne aynı anda 100 sipariş verir ve sonuçlarını bekler.
// Beklenen: tam 50 Confirmed, 50 Cancelled, kalan stok 0.
import http from 'k6/http';
import { check, fail, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const ORDER_API = 'http://order-api:8080';
const STOCK_API = 'http://stock-api:8080';
const PRODUCT_ID = 3; // Monitor

const confirmed = new Counter('orders_confirmed');
const cancelled = new Counter('orders_cancelled');

export const options = {
  scenarios: {
    orders: { executor: 'per-vu-iterations', vus: 100, iterations: 1, maxDuration: '2m' },
  },
  // Sayılar tutmazsa test başarısız olur.
  thresholds: {
    orders_confirmed: ['count==50'],
    orders_cancelled: ['count==50'],
    checks: ['rate==1'],
  },
};

const getStock = () => http.get(`${STOCK_API}/products/${PRODUCT_ID}`).json('stockQuantity');

export function setup() {
  const stock = getStock();
  if (stock !== 50) fail(`Stok 50 olmalı, şu an ${stock}. Önce: docker compose down -v && docker compose up -d`);
}

export default function () {
  const body = JSON.stringify({
    customerEmail: 'load@example.com',
    customerPhone: '+905550000000',
    items: [{ productId: PRODUCT_ID, quantity: 1 }],
  });
  const response = http.post(`${ORDER_API}/orders`, body, { headers: { 'Content-Type': 'application/json' } });
  if (!check(response, { 'sipariş alındı (202)': (r) => r.status === 202 })) return;

  const url = `${ORDER_API}/orders/${response.json('id')}`;
  for (let i = 0; i < 60; i++) {
    sleep(1);
    const status = http.get(url, { tags: { name: 'GET /orders/{id}' } }).json('status');
    if (status === 'Confirmed') return confirmed.add(1);
    if (status === 'Cancelled') return cancelled.add(1);
  }
}

export function teardown() {
  check(getStock(), { 'kalan stok 0': (stock) => stock === 0 });
}
