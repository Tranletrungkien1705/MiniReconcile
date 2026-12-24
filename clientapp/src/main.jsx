import React from 'react'
import { createRoot } from 'react-dom/client'
import { BrowserRouter } from 'react-router-dom'
import App from './App.jsx'
import './vinacore-ui/styles/vinacore-responsive.css'
import './styles.css'
import './dash.css'
import { VinaI18nProvider } from './vinacore-ui/index.js'

createRoot(document.getElementById('root')).render(
  <BrowserRouter>
    <VinaI18nProvider>
      <App />
    </VinaI18nProvider>
  </BrowserRouter>
)
