import { useEffect, useState } from 'react';
import { createOrder, getOrder, getProduct, type CreateOrderRequest, type Order, type Product } from './api';
import { OrderForm } from './OrderForm';
import { OrderList, type TrackedOrder } from './OrderList';
import { Summary } from './Summary';

// Stock.Api'de ürün listesi endpoint'i yok; örnek ürünler tek tek okunur.
const PRODUCT_IDS = [1, 2, 3, 4, 5];

export function App() {
  const [products, setProducts] = useState<Product[]>([]);
  const [orders, setOrders] = useState<TrackedOrder[]>([]);
  const [stockError, setStockError] = useState('');

  async function loadProducts() {
    try {
      setProducts(await Promise.all(PRODUCT_IDS.map(getProduct)));
      setStockError('');
    } catch {
      setStockError('Stock.Api cevap vermiyor. Sipariş yine de verilebilir.');
    }
  }

  useEffect(() => {
    loadProducts();
  }, []);

  // Bekleyen sipariş varken durumlar saniyede bir sorgulanır.
  // orders her değiştiğinde effect yeniden çalışır; bekleyen kalmayınca durur.
  useEffect(() => {
    const pending = orders.filter((order) => order.status === 'Pending');
    if (pending.length === 0) return;

    const timer = setTimeout(async () => {
      // Servise ulaşılamazsa eski durum korunur, bir sonraki turda tekrar denenir.
      const latest = await Promise.all(pending.map((order) => getOrder(order.id).catch((): Order => order)));

      setOrders((current) =>
        current.map((order) => ({ ...order, ...latest.find((item) => item.id === order.id) })),
      );
      loadProducts();
    }, 1000);

    return () => clearTimeout(timer);
  }, [orders]);

  async function submitOrder(request: CreateOrderRequest) {
    const { order, correlationId } = await createOrder(request);
    setOrders((current) => [{ ...order, correlationId }, ...current]);
  }

  return (
    <main>
      <h1>Sipariş Ekranı</h1>
      <Summary orders={orders} />
      <OrderForm products={products} stockError={stockError} onSubmit={submitOrder} />
      <OrderList orders={orders} products={products} />
    </main>
  );
}
