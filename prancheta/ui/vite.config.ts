import { defineConfig } from 'vite';
import react from '@vitejs/plugin-react';
// Em "npm run dev", os cálculos vêm do servidor de prévia em C# (pasta /previa).
export default defineConfig({ base: './', plugins: [react()], server: { proxy: { '/api': 'http://localhost:5080' } } });
