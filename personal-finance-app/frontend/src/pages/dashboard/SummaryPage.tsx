import { useEffect, useMemo, useState } from 'react'
import { apiRequest, apiRequestAllPages } from '../../api/client'
import type { PagedResponse } from '../../api/client'
import { authRequest } from '../auth/auth'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import { CategoryIcon } from './CategoryIcon'
import { getCategoryIconName } from './categoryIcons'
import MainNavigation from './MainNavigation'
import MonthPicker from './MonthPicker'
import '../../styles/dashboard.css'
import '../../styles/summary.css'

type Transaction = {
  id: string
  categoryId: string
  categoryName: string
  amount: number
  type: 'Income' | 'Expense'
  date: string
}

type Category = {
  id: string
  name: string
  type: 'Income' | 'Expense'
  icon?: string
}

type CategoryExpense = {
  id: string
  name: string
  icon: string
  amount: number
  percentage: number
  color: string
}

type CategoryExpenseSummary = Omit<CategoryExpense, 'color'>

const money = new Intl.NumberFormat('en-IE', { style: 'currency', currency: 'EUR' })
const monthName = new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' })
const categoryColorPalette = [
  '#f1c40f', '#e67e22', '#e74c3c', '#8e44ad', '#3498db',
  '#27ae60', '#e84393', '#16a085', '#795548', '#7f8c8d',
]

function categoryColorAt(index: number) {
  if (index < categoryColorPalette.length) return categoryColorPalette[index]
  const extraIndex = index - categoryColorPalette.length
  const hue = ((160 + extraIndex * 137.508) % 360).toFixed(2)
  const shade = Math.floor(extraIndex / 360)
  const saturation = 68 - (shade % 4) * 8
  const lightness = 46 + (Math.floor(shade / 4) % 4) * 7
  return `hsl(${hue} ${saturation}% ${lightness}%)`
}

function getCategoryColors(categories: Category[]) {
  const categoriesByName = categories
    .filter(category => category.type === 'Expense')
    .sort((first, second) => first.name.localeCompare(second.name) || first.id.localeCompare(second.id))
  const preferredColors: Record<string, string> = {
    leisure: '#e67e22',
    housing: '#3498db',
    food: '#f1c40f',
    other: '#8e44ad',
    health: '#d000d0',
    transport: '#27ae60',
    subscription: '#7f8c8d',
    subscriptions: '#7f8c8d',
  }
  const colors = new Map<string, string>()
  const usedColors = new Set<string>()

  for (const category of categoriesByName) {
    const color = preferredColors[category.name.trim().toLowerCase()]
    if (color && !usedColors.has(color)) {
      colors.set(category.id, color)
      usedColors.add(color)
    }
  }

  let paletteIndex = 0
  let extraIndex = 0
  for (const category of categoriesByName) {
    if (colors.has(category.id)) continue
    while (paletteIndex < categoryColorPalette.length && usedColors.has(categoryColorPalette[paletteIndex])) {
      paletteIndex += 1
    }
    let color: string
    if (paletteIndex < categoryColorPalette.length) {
      color = categoryColorPalette[paletteIndex]
      paletteIndex += 1
    } else {
      do {
        color = categoryColorAt(categoryColorPalette.length + extraIndex)
        extraIndex += 1
      } while (usedColors.has(color))
    }
    colors.set(category.id, color)
    usedColors.add(color)
  }

  return colors
}

function periodRange(year: number, month: number) {
  const lastDay = new Date(year, month, 0).getDate()
  const formattedMonth = String(month).padStart(2, '0')
  return {
    from: `${year}-${formattedMonth}-01`,
    to: `${year}-${formattedMonth}-${lastDay}`,
  }
}

function shiftMonth(period: { year: number; month: number }, direction: -1 | 1) {
  if (direction === -1) {
    return period.month === 1
      ? { year: period.year - 1, month: 12 }
      : { year: period.year, month: period.month - 1 }
  }
  return period.month === 12
    ? { year: period.year + 1, month: 1 }
    : { year: period.year, month: period.month + 1 }
}

function categoryIconPosition(category: CategoryExpense & { offset: number }) {
  const angle = ((category.offset + category.percentage / 2) / 100) * Math.PI * 2 - Math.PI / 2
  const radius = 108
  return {
    left: `calc(50% + ${Math.cos(angle) * radius}px)`,
    top: `calc(50% + ${Math.sin(angle) * radius}px)`,
  }
}

export default function SummaryPage({
  user,
  onNavigate,
  onLogout,
}: {
  user: User
  onNavigate: (page: AuthPageMode) => void
  onLogout: () => void
}) {
  const today = new Date()
  const [period, setPeriod] = useState({ year: today.getFullYear(), month: today.getMonth() + 1 })
  const [latestTransactionMonth, setLatestTransactionMonth] = useState<{ year: number; month: number } | null>(null)
  const [periodReady, setPeriodReady] = useState(false)
  const [transactions, setTransactions] = useState<Transaction[]>([])
  const [categoryMetadata, setCategoryMetadata] = useState<Category[]>([])
  const [hoveredCategory, setHoveredCategory] = useState<CategoryExpense | null>(null)
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    let active = true
    Promise.all([
      apiRequest<PagedResponse<Transaction>>('transactions', {
        sortBy: 'Date',
        sortDirection: 'Desc',
        page: 1,
        pageSize: 1,
      }),
      apiRequest<Category[]>('categories'),
    ])
      .then(([result, loadedCategories]) => {
        if (!active) return
        setCategoryMetadata(loadedCategories)
        const latestTransaction = result.items[0]
        if (latestTransaction) {
          const latestDate = new Date(latestTransaction.date)
          const latestMonth = {
            year: latestDate.getUTCFullYear(),
            month: latestDate.getUTCMonth() + 1,
          }
          setLatestTransactionMonth(latestMonth)
          setPeriod(latestMonth)
        }
        setPeriodReady(true)
      })
      .catch(requestError => {
        if (active) {
          setError(requestError instanceof Error ? requestError.message : 'Unable to load the summary.')
          setBusy(false)
        }
      })
    return () => { active = false }
  }, [])

  useEffect(() => {
    if (!periodReady) return
    let active = true
    apiRequestAllPages<Transaction>('transactions', periodRange(period.year, period.month))
      .then(result => {
        if (active) setTransactions(result)
      })
      .catch(requestError => {
        if (active) setError(requestError instanceof Error ? requestError.message : 'Unable to load the summary.')
      })
      .finally(() => {
        if (active) setBusy(false)
      })
    return () => { active = false }
  }, [period.year, period.month, periodReady])

  const expenses = useMemo(() => transactions.filter(transaction => transaction.type === 'Expense'), [transactions])
  const totalExpenses = useMemo(() => expenses.reduce((total, transaction) => total + transaction.amount, 0), [expenses])
  const categoryColors = getCategoryColors(categoryMetadata)
  const groupedCategories = useMemo<CategoryExpenseSummary[]>(() => {
    const grouped = expenses.reduce<Map<string, { name: string; amount: number }>>((totals, transaction) => {
      const id = transaction.categoryId || transaction.categoryName
      const existing = totals.get(id)
      if (existing) {
        existing.amount += transaction.amount
      } else {
        totals.set(id, { name: transaction.categoryName, amount: transaction.amount })
      }
      return totals
    }, new Map())
    return [...grouped.entries()]
      .map(([id, categoryExpense]) => {
        const category = categoryMetadata.find(item => item.id === id)
        return {
          id,
          name: category?.name ?? categoryExpense.name,
          icon: getCategoryIconName(category ?? { name: categoryExpense.name, type: 'Expense' }),
          amount: categoryExpense.amount,
          percentage: totalExpenses === 0 ? 0 : categoryExpense.amount / totalExpenses * 100,
        }
      })
      .sort((first, second) => second.amount - first.amount)
  }, [expenses, totalExpenses, categoryMetadata])
  const categories: CategoryExpense[] = groupedCategories.map(category => ({
    ...category,
    color: categoryColors.get(category.id) ?? '#704083',
  }))

  const periodDate = new Date(period.year, period.month - 1, 1)
  const nextDisabled = !latestTransactionMonth
    || period.year > latestTransactionMonth.year
    || (period.year === latestTransactionMonth.year && period.month >= latestTransactionMonth.month)
  const segments = categories.reduce<{ offset: number; items: Array<CategoryExpense & { offset: number }> }>(
    (state, category) => ({
      offset: state.offset + category.percentage,
      items: [...state.items, { ...category, offset: state.offset }],
    }),
    { offset: 0, items: [] },
  ).items

  function changeMonth(direction: -1 | 1) {
    setError('')
    setPeriod(current => shiftMonth(current, direction))
  }

  async function logout() {
    try {
      await authRequest<void>('logout')
    } finally {
      onLogout()
    }
  }

  return (
    <div className="dashboard summary-page">
      <header className="dashboard-header">
        <div>
          <span className="eyebrow">PERSONAL FINANCE</span>
          <h2 id="form-title">Monthly summary, {user.name}.</h2>
          <p className="subtitle">See where your money goes.</p>
        </div>
        <button className="dashboard-logout" onClick={logout}>Sign out</button>
      </header>
      <MainNavigation page="summary" onNavigate={onNavigate} />

      {busy && <p role="status">Loading your summary...</p>}
      {error && <p className="error" role="alert">{error}</p>}
      {!busy && !error && (
        <>
          <section className="summary-total" aria-label="Total monthly expenses">
            <div>
              <span>Total expenses</span>
              <strong>{money.format(totalExpenses)}</strong>
              <small>{categories.length === 1 ? '1 category with expenses' : `${categories.length} categories with expenses`}</small>
            </div>
            <span className="summary-total__icon" aria-hidden="true">€</span>
          </section>

          <MonthPicker
            monthLabel={monthName.format(periodDate)}
            onMonthChange={changeMonth}
            nextDisabled={nextDisabled}
          />

          <section className="summary-breakdown" aria-labelledby="category-expenses-title">
            <div className="dashboard-section-title">
              <div>
                <h3 id="category-expenses-title">Expenses by category</h3>
                <p className="section-caption">Expense distribution in {monthName.format(periodDate)}</p>
              </div>
            </div>
            {categories.length > 0 ? (
              <div className="summary-chart-layout">
                <div className="donut-chart" role="group" aria-label="Expenses by category chart">
                  <svg viewBox="0 0 42 42" aria-hidden="true" focusable="false">
                    {segments.map(category => (
                      <circle
                        key={category.id}
                        className="donut-chart__segment"
                        cx="21"
                        cy="21"
                        r="15.9155"
                        fill="transparent"
                        stroke={category.color}
                        strokeDasharray={`${category.percentage} ${100 - category.percentage}`}
                        strokeDashoffset={-category.offset}
                        pointerEvents="stroke"
                        onPointerEnter={() => setHoveredCategory(category)}
                        onPointerLeave={() => setHoveredCategory(null)}
                      />
                    ))}
                  </svg>
                  {segments.map(category => (
                    <span
                      key={`icon-${category.id}`}
                      className="donut-chart__category-icon"
                      style={{ ...categoryIconPosition(category), color: category.color }}
                      aria-hidden="true"
                    >
                      <CategoryIcon name={category.icon} />
                    </span>
                  ))}
                  <div className="donut-chart__label"><strong>{money.format(totalExpenses)}</strong><span>total</span></div>
                  {hoveredCategory && (
                    <div className="donut-chart__tooltip" role="tooltip">
                      <span>{hoveredCategory.name}</span>
                      <strong>{hoveredCategory.percentage.toFixed(1)}%</strong>
                    </div>
                  )}
                </div>
                <ul className="category-list">
                  {categories.map(category => (
                    <li key={category.id}>
                      <i style={{ backgroundColor: category.color, color: category.color }} aria-hidden="true" />
                      <span className="category-list__name">{category.name}</span>
                      <strong>{category.percentage.toFixed(1)}%</strong>
                      <small>{money.format(category.amount)}</small>
                    </li>
                  ))}
                </ul>
              </div>
            ) : <p className="dashboard-empty">There are no expenses recorded this month.</p>}
          </section>
        </>
      )}
    </div>
  )
}
