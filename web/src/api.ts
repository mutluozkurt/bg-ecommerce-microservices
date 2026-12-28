export interface Product {
  id: number;
  name: string;
  stockQuantity: number;
}

export interface OrderItem {
  productId: number;
  quantity: number;
}

export interface CreateOrderRequest {
  customerEmail: string;
  customerPhone: string;
  items: OrderItem[];
}

export interface Order {
  id: string;
  customerEmail: string;
  status: 'Pending' | 'Confirmed' | 'Cancelled';
  cancelReason: string | null;
  createdAt: string;
  items: OrderItem[];
}

export interface OrderPage {
  items: Order[];
  total: number;
  pending: number;
  confirmed: number;
  cancelled: number;
}

export async function getProduct(id: number): Promise<Product> {
  const response = await fetch(`/api/products/${id}`);
  if (!response.ok) throw new Error('Stock.Api cevap vermiyor.');
  return response.json();
}

export async function getOrders(page: number, pageSize: number): Promise<OrderPage> {
  const response = await fetch(`/api/orders?page=${page}&pageSize=${pageSize}`);
  if (!response.ok) throw new Error('Order.Api cevap vermiyor.');
  return response.json();
}

export async function createOrder(request: CreateOrderRequest) {
  const response = await fetch('/api/orders', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(request),
  });

  if (response.status === 400) {
    const problem: { errors: Record<string, string[]> } = await response.json();
    throw new Error(Object.values(problem.errors).flat().join(' '));
  }
  if (!response.ok) throw new Error('Order.Api cevap vermiyor.');

  const order: Order = await response.json();
  return { order, correlationId: response.headers.get('X-Correlation-Id') ?? '' };
}
