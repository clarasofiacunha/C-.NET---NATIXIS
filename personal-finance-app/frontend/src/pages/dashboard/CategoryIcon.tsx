import type { ReactNode } from 'react'
import { resolveCategoryIconName } from './categoryIcons'

const categoryIconShapes: Record<string, ReactNode> = {
  receipt: <><path d="M5 3.5h14v17l-2.5-1.6L14 20.5l-2-1.6-2 1.6-2.5-1.6L5 20.5z" /><path d="M8 8h8M8 12h8M8 16h4" /></>,
  home: <><path d="m3 10 9-7 9 7" /><path d="M5 9v12h14V9M9 21v-7h6v7" /></>,
  cart: <><path d="M3 4h2l2.2 10.5a2 2 0 0 0 2 1.5h8.6a2 2 0 0 0 1.9-1.4L21 8H6" /><circle cx="10" cy="19" r="1" /><circle cx="18" cy="19" r="1" /></>,
  car: <><path d="m5 11 2-5h10l2 5 1 2v5H4v-5z" /><path d="M5 11h14M7 18v2M17 18v2" /><circle cx="7.5" cy="15" r="1" /><circle cx="16.5" cy="15" r="1" /></>,
  ticket: <><path d="M4 6h16v4a2 2 0 0 0 0 4v4H4v-4a2 2 0 0 0 0-4z" /><path d="M13 8v2M13 14v2" /></>,
  book: <><path d="M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 0 4 22z" /><path d="M4 5.5v14A2.5 2.5 0 0 1 6.5 17H20M8 7h8" /></>,
  gift: <><rect x="3" y="9" width="18" height="12" rx="1" /><path d="M2 6h20v4H2zM12 6v15M12 6H8.5a2 2 0 1 1 2-2c0 1.1 1.5 2 1.5 2Zm0 0h3.5a2 2 0 1 0-2-2c0 1.1-1.5 2-1.5 2Z" /></>,
  lipstick: <><path d="M7 10h10v11H7zM9 10V6l3-3 3 3v4M9 17h6" /></>,
  palette: <><path d="M12 3a9 9 0 1 0 0 18h1.2a2 2 0 0 0 1.4-3.4 1.8 1.8 0 0 1 1.3-3.1H18a3 3 0 0 0 3-3A8.5 8.5 0 0 0 12 3Z" /><circle cx="7.5" cy="11" r=".8" /><circle cx="10" cy="7.5" r=".8" /><circle cx="15" cy="7.5" r=".8" /></>,
  plane: <><path d="m2 12 20-9-6 18-4-7-10-2z" /><path d="m12 14 4-5" /></>,
  medical: <><path d="M12 21s-8-4.5-8-11a4.5 4.5 0 0 1 8-2.8A4.5 4.5 0 0 1 20 10c0 6.5-8 11-8 11Z" /><path d="M12 9v6M9 12h6" /></>,
  monitor: <><rect x="3" y="4" width="18" height="13" rx="2" /><path d="M8 21h8M12 17v4" /></>,
  briefcase: <><rect x="3" y="7" width="18" height="14" rx="2" /><path d="M8 7V4h8v3M3 12h18M10 12v2h4v-2" /></>,
  coins: <><ellipse cx="9" cy="6" rx="6" ry="3" /><path d="M3 6v5c0 1.7 2.7 3 6 3M15 6v2" /><ellipse cx="15" cy="14" rx="6" ry="3" /><path d="M9 14v5c0 1.7 2.7 3 6 3s6-1.3 6-3v-5" /></>,
  wallet: <><rect x="3" y="6" width="18" height="15" rx="2" /><path d="M3 9V6a2 2 0 0 1 2-2h13M15 13h6v4h-6a2 2 0 0 1 0-4Z" /><circle cx="17.5" cy="15" r=".5" /></>,
  paw: <><ellipse cx="12" cy="16.5" rx="5" ry="4" /><ellipse cx="5.5" cy="10" rx="2" ry="2.8" /><ellipse cx="10" cy="6.5" rx="2" ry="2.8" /><ellipse cx="15" cy="6.5" rx="2" ry="2.8" /><ellipse cx="18.5" cy="10" rx="2" ry="2.8" /></>,
  coffee: <><path d="M5 8h12v8a4 4 0 0 1-4 4H9a4 4 0 0 1-4-4zM17 10h2a2 2 0 0 1 0 4h-2M3 22h18" /><path d="M9 4c0 1 1 1 1 2M13 3c0 1 1 1 1 2" /></>,
  package: <><path d="m3 7 9-4 9 4v10l-9 4-9-4z" /><path d="m3 7 9 4 9-4M12 11v10M8 5l9 4" /></>,
}

export function CategoryIcon({ name }: { name: string }) {
  const icon = resolveCategoryIconName(name)
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      {categoryIconShapes[icon] ?? categoryIconShapes.package}
    </svg>
  )
}
