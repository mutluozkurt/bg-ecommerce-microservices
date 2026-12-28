import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

// "npm run dev" sırasında nginx.conf'un yaptığı yönlendirmeyi Vite yapar.
const removeApiPrefix = (path: string) => path.replace(/^\/api/, '');

export default defineConfig({
  plugins: [react()],
  server: {
    proxy: {
      '/api/orders': { target: 'http://localhost:5001', rewrite: removeApiPrefix },
      '/api/products': { target: 'http://localhost:5002', rewrite: removeApiPrefix },
    },
  },
});
