export type CategoryIconSource = {
  name: string
  type: 'Income' | 'Expense'
  icon?: string
}

const legacyCategoryIcons: Record<string, string> = {
  '🧾': 'receipt',
  '🏠': 'home',
  '🛒': 'cart',
  '🚗': 'car',
  '🎉': 'ticket',
  '🎟️': 'ticket',
  '📚': 'book',
  '🎁': 'gift',
  '💄': 'lipstick',
  '🎨': 'palette',
  '✈️': 'plane',
  '💊': 'medical',
  '📺': 'monitor',
  '💼': 'briefcase',
  '💶': 'coins',
  '💰': 'wallet',
  '🐾': 'paw',
  '☕': 'coffee',
  '📦': 'package',
}

export const categoryIconOptions = [
  'receipt', 'home', 'cart', 'car', 'ticket', 'book', 'gift', 'lipstick', 'palette',
  'plane', 'medical', 'monitor', 'briefcase', 'coins', 'wallet', 'paw', 'coffee', 'package',
]

const categoryIconMatchers: Array<{ keywords: string[]; icon: string }> = [
  { keywords: ['housing', 'home', 'rent', 'casa', 'moradia', 'renda'], icon: 'home' },
  { keywords: ['food', 'grocer', 'supermarket', 'comida', 'aliment', 'mercado'], icon: 'cart' },
  { keywords: ['transport', 'fuel', 'transporte', 'combust'], icon: 'car' },
  { keywords: ['leisure', 'entertainment', 'cinema', 'lazer', 'diversão'], icon: 'ticket' },
  { keywords: ['education', 'educação', 'school', 'study', 'estudo'], icon: 'book' },
  { keywords: ['gift', 'prenda', 'presente'], icon: 'gift' },
  { keywords: ['beauty', 'beleza', 'cosmetic'], icon: 'lipstick' },
  { keywords: ['hobby', 'craft', 'art', 'arte'], icon: 'palette' },
  { keywords: ['travel', 'viagem', 'holiday', 'vacation'], icon: 'plane' },
  { keywords: ['health', 'medical', 'pharmacy', 'saúde', 'farmácia'], icon: 'medical' },
  { keywords: ['subscription', 'streaming', 'assinatura'], icon: 'monitor' },
  { keywords: ['salary', 'freelance', 'income', 'salário', 'rendimento'], icon: 'coins' },
  { keywords: ['other', 'misc', 'outro'], icon: 'package' },
]

export function getCategoryIconName(category: CategoryIconSource) {
  if (category.icon) return legacyCategoryIcons[category.icon] ?? category.icon
  const name = category.name.toLowerCase()
  return categoryIconMatchers.find(({ keywords }) => keywords.some(keyword => name.includes(keyword)))?.icon
    ?? (category.type === 'Income' ? 'wallet' : 'receipt')
}

export function resolveCategoryIconName(name: string) {
  return legacyCategoryIcons[name] ?? name
}
