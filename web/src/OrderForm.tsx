import { useState, type FormEvent } from 'react';
import type { CreateOrderRequest, Product } from './api';

interface Props {
  products: Product[];
  stockError: string;
  onSubmit: (request: CreateOrderRequest) => Promise<void>;
}

export function OrderForm({ products, stockError, onSubmit }: Props) {
  const [email, setEmail] = useState('test@example.com');
  const [phone, setPhone] = useState('+905551112233');
  const [quantities, setQuantities] = useState<Record<number, number>>({ 1: 1 });
  const [error, setError] = useState('');
  const [sending, setSending] = useState(false);

  async function handleSubmit(event: FormEvent) {
    event.preventDefault();
    setError('');
    setSending(true);

    const items = products
      .map((product) => ({ productId: product.id, quantity: quantities[product.id] ?? 0 }))
      .filter((item) => item.quantity !== 0);

    try {
      // Doğrulama Order.Api'de yapılır; hata mesajları oradan gelir.
      await onSubmit({ customerEmail: email, customerPhone: phone, items });
    } catch (e) {
      setError((e as Error).message);
    } finally {
      setSending(false);
    }
  }

  return (
    <form className="card" onSubmit={handleSubmit}>
      <h2>Ürünler</h2>
      {stockError && <p className="warning" role="status">{stockError}</p>}

      <table>
        <thead>
          <tr>
            <th>Ürün</th>
            <th className="number">Stok</th>
            <th className="number">Adet</th>
          </tr>
        </thead>
        <tbody>
          {products.map((product) => (
            <tr key={product.id}>
              <td>{product.name}</td>
              <td className="number">{product.stockQuantity}</td>
              <td className="number">
                <input
                  type="number"
                  aria-label={`${product.name} adedi`}
                  value={quantities[product.id] ?? 0}
                  onChange={(e) => setQuantities({ ...quantities, [product.id]: Number(e.target.value) })}
                />
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <div className="fields">
        <label>
          E-posta
          <input value={email} onChange={(e) => setEmail(e.target.value)} />
        </label>
        <label>
          Telefon
          <input value={phone} onChange={(e) => setPhone(e.target.value)} />
        </label>
        <button disabled={sending}>Sipariş ver</button>
      </div>

      {error && <p className="error" role="alert">{error}</p>}
    </form>
  );
}
