import { useEffect, useState } from 'react';
import { createOrder, getOrders, getProduct, type CreateOrderRequest, type OrderPage, type Product } from './api';
import { OrderForm } from './OrderForm';
import { OrderList } from './OrderList';
import { Summary } from './Summary';

// Stock.Api'de ürün listesi endpoint'i yok; örnek ürünler tek tek okunur.
const PRODUCT_IDS = [1, 2, 3, 4, 5];
const PAGE_SIZE = 10;

export function App() {
  const [products, setProducts] = useState<Product[]>([]);
  const [stockError, setStockError] = useState('');
  const [page, setPage] = useState(1);
  const [orders, setOrders] = useState<OrderPage>({ items: [], total: 0, pending: 0, confirmed: 0, cancelled: 0 });
  const [orderError, setOrderError] = useState('');

  // Correlation id yalnızca POST cevabında gelir: { sipariş no: correlation id }
  const [correlationIds, setCorrelationIds] = useState<Record<string, string>>({});

  const hasPending = orders.pending > 0;

  async function loadProducts() {
    try {
      setProducts(await Promise.all(PRODUCT_IDS.map(getProduct)));
      setStockError('');
    } catch {
      setStockError('Stock.Api cevap vermiyor. Sipariş yine de verilebilir.');
    }
  }

  // Sayfa değişince ve yeni sipariş verilince (correlationIds değişir) liste yeniden okunur.
  // Bekleyen sipariş varken saniyede bir yenilenir, kalmayınca durur.
  useEffect(() => {
    let active = true;

    async function load() {
      loadProducts();
      try {
        const result = await getOrders(page, PAGE_SIZE);
        if (!active) return; // Bu sırada sayfa değişti, eski cevabı yok say.
        setOrders(result);
        setOrderError('');
      } catch (e) {
        if (active) setOrderError((e as Error).message);
      }
    }

    load();
    const timer = hasPending ? setInterval(load, 1000) : undefined;

    return () => {
      active = false;
      clearInterval(timer);
    };
  }, [page, hasPending, correlationIds]);

  async function submitOrder(request: CreateOrderRequest) {
    const { order, correlationId } = await createOrder(request);
    setCorrelationIds((current) => ({ ...current, [order.id]: correlationId }));
    setPage(1);
  }

  return (
    <main>
      <h1>Sipariş Ekranı</h1>
      <Summary orders={orders} />
      <OrderForm products={products} stockError={stockError} onSubmit={submitOrder} />
      <OrderList
        orders={orders}
        products={products}
        correlationIds={correlationIds}
        error={orderError}
        page={page}
        pageCount={Math.max(1, Math.ceil(orders.total / PAGE_SIZE))}
        onPageChange={setPage}
      />
    </main>
  );
}
