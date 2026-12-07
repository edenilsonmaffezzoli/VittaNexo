import clsx from 'clsx';

// Arquivos em /public/brand: cópias dos originais Pulso Vivo com o nome em contorno
// e a área do SVG ajustada ao desenho. Ver public/brand/README.md.
// Respeita o caminho base do site (ex.: /VittaNexo/ no GitHub Pages).
const BRAND = `${import.meta.env.BASE_URL}brand/`;

const FILES = {
  horizontal: { src: BRAND + 'pulso-vivo-horizontal.svg', ratio: 461.32 / 90 },
  negative: { src: BRAND + 'pulso-vivo-horizontal-negativo.svg', ratio: 461.32 / 90 },
  vertical: { src: BRAND + 'pulso-vivo-vertical.svg', ratio: 203.82 / 161.45 },
  symbol: { src: BRAND + 'pulso-vivo-simbolo.svg', ratio: 146 / 90 },
  'symbol-negative': { src: BRAND + 'pulso-vivo-simbolo-negativo.svg', ratio: 146 / 90 },
  mono: { src: BRAND + 'pulso-vivo-monocromatico.svg', ratio: 461.32 / 90 },
} as const;

export type LogoVariant = keyof typeof FILES;

interface LogoProps {
  variant?: LogoVariant;
  /** Largura em px. Mínimo de marca: 120 px no horizontal e 24 px no símbolo. */
  width: number;
  className?: string;
  /** Use quando o logo estiver ao lado de um texto que já diz "VittaNexo". */
  decorative?: boolean;
}

export function Logo({ variant = 'horizontal', width, className, decorative = false }: LogoProps) {
  const file = FILES[variant];
  return (
    <img
      src={file.src}
      width={width}
      height={Math.round(width / file.ratio)}
      alt={decorative ? '' : 'VittaNexo'}
      aria-hidden={decorative || undefined}
      draggable={false}
      className={clsx('block select-none', className)}
    />
  );
}

// Símbolo desenhado inline para animar o traço do pulso no carregamento.
// Geometria e cores idênticas a pulso-vivo-simbolo.svg.
export function AnimatedSymbol({ size = 64, className }: { size?: number; className?: string }) {
  return (
    <svg
      width={size}
      height={Math.round((size * 90) / 146)}
      viewBox="0 13 146 90"
      className={className}
      role="img"
      aria-label="VittaNexo"
    >
      <g transform="translate(7 4)" fill="none" strokeLinecap="round" strokeLinejoin="round">
        <path d="M22 25 C8 33 8 75 22 83 M110 25 C124 33 124 75 110 83" stroke="#197C78" strokeWidth="8" />
        <path
          d="M10 54 H32 L45 26 L62 79 L78 43 L88 54 H122"
          stroke="#F26B5B"
          strokeWidth="10"
          strokeDasharray="220"
          className="animate-pulse-draw motion-reduce:animate-none"
        />
        <circle cx="62" cy="79" r="6" fill="#102A43" stroke="none" />
      </g>
    </svg>
  );
}
