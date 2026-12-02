export function monthDateRange(year: number, month: number) {
  const formattedMonth = String(month).padStart(2, '0')
  const lastDay = new Date(year, month, 0).getDate()
  return {
    from: `${year}-${formattedMonth}-01`,
    to: `${year}-${formattedMonth}-${lastDay}`,
  }
}
