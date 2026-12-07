/** @type {import('tailwindcss').Config} */
// Tokens da identidade VittaNexo (Pulso Vivo). Fonte: Identidade Visual/VittaNexo-brand-kit/04-design-system/tokens.json.
// Somente cores oficiais. Tons suaves usam a cor oficial com opacidade (ex.: bg-state-success/10).
export default {
  content: ['./index.html', './src/**/*.{js,ts,jsx,tsx}'],
  theme: {
    extend: {
      colors: {
        brand: {
          ink: '#102A43',
          coral: '#F26B5B',
          teal: '#197C78',
          mint: '#BFE8D8',
          sky: '#D9F1F3',
          sand: '#FFF8F2',
          white: '#FFFFFF',
          dark: '#0E1726',
        },
        text: {
          primary: '#102A43',
          secondary: '#62748A',
          inverse: '#FFFFFF',
          link: '#197C78',
        },
        surface: {
          default: '#FFF8F2',
          raised: '#FFFFFF',
          brand: '#0E1726',
        },
        border: {
          subtle: '#DCE5EC',
        },
        state: {
          success: '#23836B',
          warning: '#B97818',
          error: '#C84646',
          info: '#2A6FBD',
        },
        skeleton: '#E8EEF1',
      },
      fontFamily: {
        display: ['Manrope', 'Inter', 'system-ui', 'sans-serif'],
        sans: ['Inter', 'system-ui', 'sans-serif'],
        mono: ['"Roboto Mono"', 'monospace'],
      },
      // Escala semântica. As classes padrão do Tailwind (text-sm, text-lg...) continuam disponíveis.
      fontSize: {
        display: ['36px', { lineHeight: '1.15', letterSpacing: '-0.02em', fontWeight: '700' }],
        title: ['28px', { lineHeight: '1.2', letterSpacing: '-0.015em', fontWeight: '700' }],
        heading: ['20px', { lineHeight: '1.3', letterSpacing: '-0.01em', fontWeight: '600' }],
        metric: ['28px', { lineHeight: '1.15', letterSpacing: '-0.01em', fontWeight: '600' }],
        body: ['16px', { lineHeight: '1.5' }],
        'body-sm': ['14px', { lineHeight: '1.45' }],
        caption: ['12px', { lineHeight: '1.4' }],
      },
      borderRadius: {
        sm: '8px',
        md: '12px',
        lg: '18px',
        xl: '28px',
        pill: '999px',
      },
      boxShadow: {
        sm: '0 1px 2px rgba(16,42,67,.04), 0 2px 8px rgba(16,42,67,.06)',
        md: '0 8px 24px rgba(16,42,67,.10)',
        lg: '0 18px 60px rgba(16,42,67,.16)',
      },
      ringColor: {
        focus: '#BFE8D8',
      },
      transitionTimingFunction: {
        calm: 'cubic-bezier(.2,.7,.2,1)',
      },
      keyframes: {
        'pulse-draw': {
          '0%': { strokeDashoffset: '220' },
          '55%': { strokeDashoffset: '0' },
          '100%': { strokeDashoffset: '-220' },
        },
        shimmer: {
          '100%': { transform: 'translateX(100%)' },
        },
        'fade-in': {
          from: { opacity: '0', transform: 'translateY(4px)' },
          to: { opacity: '1', transform: 'translateY(0)' },
        },
        'scale-in': {
          from: { opacity: '0', transform: 'translateY(8px) scale(.98)' },
          to: { opacity: '1', transform: 'translateY(0) scale(1)' },
        },
      },
      animation: {
        'pulse-draw': 'pulse-draw 1.8s cubic-bezier(.65,0,.35,1) infinite',
        shimmer: 'shimmer 1.6s infinite',
        'fade-in': 'fade-in .2s ease-out both',
        'scale-in': 'scale-in .2s cubic-bezier(.2,.7,.2,1) both',
      },
    },
  },
  plugins: [],
};
