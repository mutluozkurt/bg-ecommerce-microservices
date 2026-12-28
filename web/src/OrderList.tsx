import type { Order, Product } from './api';

// Order.Api'nin cevabına, Seq'te aramak için correlation id eklenir.
export type TrackedOrder = Order & { correlationId: string };

const STATUS_TEXT = {
  Pending: 'Bekliyor',
  Confirmed: 'Onaylandı',
  Cancelled: 'İptal edildi',
};

function seqUrl(correlationId: string) {
  return `http://localhost:5341/#/events?filter=${encodeURIComponent(`CorrelationId = '${correlationId}'`)}`;
}

export function OrderList({ orders, products }: { orders: TrackedOrder[]; products: Product[] }) {
  const productName = (id: number) => products.find((product) => product.id === id)?.name ?? `Ürün ${id}`;

  return (
    <section className="card">
      <h2>Siparişler</h2>
      {orders.length === 0 && <p className="muted">Bu sayfada henüz sipariş verilmedi.</p>}

      <ul>
        {orders.map((order) => (
          <li key={order.id}>
            <div>
              <strong>
                {order.items.map((item) => `${item.quantity} × ${productName(item.productId)}`).join(', ')}
              </strong>
              <span className="muted">
                {new Date(order.createdAt).toLocaleTimeString('tr-TR')} · {order.id}
              </span>
              {order.cancelReason && <span>Neden: {order.cancelReason}</span>}
            </div>
            <div className="result">
              <span className={`status ${order.status.toLowerCase()}`} title={order.status}>
                {STATUS_TEXT[order.status]}
              </span>
              <a href={seqUrl(order.correlationId)} target="_blank" rel="noreferrer">Loglar</a>
            </div>
          </li>
        ))}
      </ul>
    </section>
  );
}
