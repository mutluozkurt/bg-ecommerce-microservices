import { STATUS_TEXT, type Order } from './api';

const STATUSES: Order['status'][] = ['Pending', 'Confirmed', 'Cancelled'];

// Sayılar yalnızca bu sayfada verilen siparişleri kapsar.
export function Summary({ orders }: { orders: Order[] }) {
  return (
    <div className="summary">
      {STATUSES.map((status) => (
        <div key={status}>
          <span>{STATUS_TEXT[status]}</span>
          <strong>{orders.filter((order) => order.status === status).length}</strong>
        </div>
      ))}
    </div>
  );
}
