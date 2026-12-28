import { STATUS_TEXT, type Order, type Product } from './api';

// Order.Api'nin cevabına, Seq'te aramak için correlation id eklenir.
export type TrackedOrder = Order & { correlationId: string };

function seqUrl(correlationId: string) {
  return `http://localhost:5341/#/events?filter=${encodeURIComponent(`CorrelationId = '${correlationId}'`)}`;
}

export function OrderList({ orders, products }: { orders: TrackedOrder[]; products: Product[] }) {
  const productName = (id: number) => products.find((product) => product.id === id)?.name ?? `Ürün ${id}`;

  return (
    <section className="card">
      <h2>Siparişler</h2>
      {orders.length === 0 && <p className="muted">Bu sayfada henüz sipariş verilmedi.</p>}

      {orders.length > 0 && (
        <div className="table-scroll">
          <table>
            <thead>
              <tr>
                <th>Saat</th>
                <th>Sipariş No</th>
                <th>Ürünler</th>
                <th>Durum</th>
                <th>Loglar</th>
              </tr>
            </thead>
            <tbody>
              {orders.map((order) => (
                <tr key={order.id}>
                  <td>{new Date(order.createdAt).toLocaleTimeString('tr-TR')}</td>
                  <td className="order-id">{order.id}</td>
                  <td>
                    {order.items.map((item) => `${item.quantity} × ${productName(item.productId)}`).join(', ')}
                    {order.cancelReason && <div className="muted">{order.cancelReason}</div>}
                  </td>
                  <td>
                    <span className={`status ${order.status.toLowerCase()}`}>{STATUS_TEXT[order.status]}</span>
                  </td>
                  <td>
                    <a className="log-link" href={seqUrl(order.correlationId)} target="_blank" rel="noreferrer">
                      Logları aç
                    </a>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
}
