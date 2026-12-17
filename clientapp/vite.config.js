import { defineConfig } from 'vite'
import react from '@vitejs/plugin-react'

// SPA build ra tháº³ng ../wwwroot Ä‘á»ƒ ASP.NET serve tÄ©nh. emptyOutDir=false Ä‘á»ƒ giá»¯ file khĂ¡c trong wwwroot.
export default defineConfig({
  plugins: [react()],
  base: '/',
  build: {
    rollupOptions: {
      output: {
        manualChunks(id) {
          if (id.includes('node_modules')) {
            if (id.includes('react-dom') || id.includes('react-router') || /[/\\]react[/\\]/.test(id)) return 'vendor-react';
            return 'vendor-misc';
          }
          if (id.includes('vinacore-ui')) return 'vendor-vinacore-ui';
          if (id.includes('/src/pages/') || id.includes('\\src\\pages\\')) return 'app-pages';
        }
      }
    },
    sourcemap: false,
    outDir: '../wwwroot',
    emptyOutDir: false,
    assetsDir: 'assets'
  },
  server: {
    proxy: { '/api': 'http://localhost:5080' }
  }
})
