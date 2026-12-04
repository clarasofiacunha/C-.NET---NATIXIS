export const euroMoney = new Intl.NumberFormat('pt-PT', { style: 'currency', currency: 'EUR' })
export const monthYear = new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' })
export const transactionDay = new Intl.DateTimeFormat('pt-PT', { day: '2-digit', month: 'short' })

export function formatDecimalInput(value: number) {
  return value.toFixed(2).replace('.', ',')
}
