import type { OrderPage } from './api';

// Sayılar Order.Api'den gelir; yalnızca ekrandaki sayfayı değil bütün siparişleri kapsar.
export function Summary({ orders }: { orders: OrderPage }) {
  return (
    <div className="summary">
      <div>
        <span>Bekleyen</span>
        <strong>{orders.pending}</strong>
      </div>
      <div>
        <span>Onaylanan</span>
        <strong>{orders.confirmed}</strong>
      </div>
      <div>
        <span>İptal edilen</span>
        <strong>{orders.cancelled}</strong>
      </div>
    </div>
  );
}
