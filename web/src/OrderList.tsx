import type { OrderPage, Product } from './api';

interface Props {
  orders: OrderPage;
  products: Product[];
  correlationIds: Record<string, string>;
  error: string;
  page: number;
  pageCount: number;
  onPageChange: (page: number) => void;
}

const STATUS_TEXT = {
  Pending: 'Bekliyor',
  Confirmed: 'Onaylandı',
  Cancelled: 'İptal edildi',
};

// Correlation id bilinmiyorsa (sayfa yenilendiyse) sipariş numarasıyla aranır; o zaman bazı loglar çıkmaz.
function seqUrl(orderId: string, correlationId?: string) {
  const filter = correlationId ? `CorrelationId = '${correlationId}'` : `OrderId = '${orderId}'`;
  return `http://localhost:5341/#/events?filter=${encodeURIComponent(filter)}`;
}

export function OrderList({ orders, products, correlationIds, error, page, pageCount, onPageChange }: Props) {
  const productName = (id: number) => products.find((product) => product.id === id)?.name ?? `Ürün ${id}`;

  return (
    <section className="card">
      <h2>Siparişler</h2>
      {error && <p className="error" role="alert">{error}</p>}

      <div className="table-scroll">
        <table>
          <thead>
            <tr>
              <th>Tarih</th>
              <th>Sipariş No</th>
              <th>Müşteri</th>
              <th>Ürünler</th>
              <th>Durum</th>
              <th>Loglar</th>
            </tr>
          </thead>
          <tbody>
            {orders.items.map((order) => (
              <tr key={order.id}>
                <td>{new Date(order.createdAt).toLocaleString('tr-TR')}</td>
                <td className="order-id">{order.id}</td>
                <td>{order.customerEmail}</td>
                <td>
                  {order.items.map((item) => `${item.quantity} × ${productName(item.productId)}`).join(', ')}
                  {order.cancelReason && <div className="muted">{order.cancelReason}</div>}
                </td>
                <td>
                  <span className={`status ${order.status.toLowerCase()}`}>{STATUS_TEXT[order.status]}</span>
                </td>
                <td>
                  <a
                    className="log-link"
                    href={seqUrl(order.id, correlationIds[order.id])}
                    target="_blank"
                    rel="noreferrer"
                  >
                    Logları aç
                  </a>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="pager">
        <span className="muted">Toplam: {orders.total}</span>
        <button disabled={page <= 1} onClick={() => onPageChange(page - 1)}>Önceki</button>
        <span>{page} / {pageCount}</span>
        <button disabled={page >= pageCount} onClick={() => onPageChange(page + 1)}>Sonraki</button>
      </div>
    </section>
  );
}
