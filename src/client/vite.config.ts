import { defineConfig } from 'vite'

export default defineConfig({
  build: {
    license: { fileName: 'licenses.txt' },
    rolldownOptions: { input: ['index.html', 'beta.html'] },
  },
})
