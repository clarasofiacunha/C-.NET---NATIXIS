import { useEffect, useMemo, useState } from 'react'
import type { FormEvent } from 'react'
import { apiMutation, apiRequest, apiRequestAllPages } from '../../api/client'
import type { PagedResponse } from '../../api/client'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import { CategoryIcon } from './CategoryIcon'
import { getCategoryIconName } from './categoryIcons'
import ConfirmDialog from './ConfirmDialog'
import MainNavigation from './MainNavigation'
import MonthPicker from './MonthPicker'
import TransactionFormModal from './TransactionFormModal'
import type { TransactionFormValues } from './TransactionFormModal'
import { monthDateRange } from './dateRanges'
import { formatDecimalInput, monthYear as monthName, transactionDay } from './formatters'
import { logoutAndExit } from './logout'
import '../../styles/dashboard.css'
import '../../styles/summary.css'

type Transaction = {
  id: string
  accountId: string
  categoryId: string
  categoryName: string
  accountName?: string
  amount: number
  type: 'Income' | 'Expense'
  date: string
  description?: string
}
type Account = { id: string; name: string }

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

function groupExpensesByCategory(transactions: Transaction[]) {
    return transactions.reduce<Map<string, { name: string; amount: number }>>((totals, transaction) => {
      if (transaction.type !== 'Expense') return totals
      const id = transaction.categoryId || transaction.categoryName
      const existing = totals.get(id)
      if (existing) {
        existing.amount += transaction.amount
      } else {
        totals.set(id, { name: transaction.categoryName, amount: transaction.amount })
      }
      return totals
    }, new Map())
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
  const [previousTransactions, setPreviousTransactions] = useState<Transaction[]>([])
  const [lastExpenseTransactions, setLastExpenseTransactions] = useState<Transaction[]>([])
  const [categoryMetadata, setCategoryMetadata] = useState<Category[]>([])
  const [accounts, setAccounts] = useState<Account[]>([])
  const [hoveredCategory, setHoveredCategory] = useState<CategoryExpense | null>(null)
  const [selectedCategoryId, setSelectedCategoryId] = useState<string | null>(null)
  const [editingTransaction, setEditingTransaction] = useState<Transaction | null>(null)
  const [transactionForm, setTransactionForm] = useState<TransactionFormValues>({
    accountId: '',
    categoryId: '',
    amount: '',
    type: 'Expense',
    date: '',
    description: '',
  })
  const [transactionSaving, setTransactionSaving] = useState(false)
  const [transactionError, setTransactionError] = useState('')
  const [confirmingDelete, setConfirmingDelete] = useState(false)
  const [reloadVersion, setReloadVersion] = useState(0)
  const [hasLoadedSummary, setHasLoadedSummary] = useState(false)
  const [updating, setUpdating] = useState(false)
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')
  const periodYear = period.year
  const periodMonth = period.month
  const previousPeriod = shiftMonth({ year: periodYear, month: periodMonth }, -1)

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
      apiRequest<Account[]>('accounts'),
    ])
      .then(([result, loadedCategories, loadedAccounts]) => {
        if (!active) return
        setCategoryMetadata(loadedCategories)
        setAccounts(loadedAccounts)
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
    const previousPeriodRange = monthDateRange(previousPeriod.year, previousPeriod.month)
    Promise.all([
      apiRequestAllPages<Transaction>('transactions', monthDateRange(periodYear, periodMonth)),
      apiRequestAllPages<Transaction>('transactions', previousPeriodRange),
      apiRequest<PagedResponse<Transaction>>('transactions', {
        to: previousPeriodRange.to,
        type: 'Expense',
        sortBy: 'Date',
        sortDirection: 'Desc',
        page: 1,
        pageSize: 1,
      }),
    ])
      .then(async ([current, previous, latestPreviousExpense]) => {
        if (!active) return
        let lastExpenses: Transaction[] = []
        const latestExpense = latestPreviousExpense.items[0]
        if (latestExpense) {
          const latestExpenseDate = new Date(latestExpense.date)
          const lastExpenseMonth = {
            year: latestExpenseDate.getUTCFullYear(),
            month: latestExpenseDate.getUTCMonth() + 1,
          }
          lastExpenses = lastExpenseMonth.year === previousPeriod.year
            && lastExpenseMonth.month === previousPeriod.month
            ? previous
            : await apiRequestAllPages<Transaction>(
              'transactions',
              monthDateRange(lastExpenseMonth.year, lastExpenseMonth.month),
            )
        }
        if (!active) return
        setTransactions(current)
        setPreviousTransactions(previous)
        setLastExpenseTransactions(lastExpenses)
        setHasLoadedSummary(true)
      })
      .catch(requestError => {
        if (active) setError(requestError instanceof Error ? requestError.message : 'Unable to load the summary.')
      })
      .finally(() => {
        if (active) {
          setBusy(false)
          setUpdating(false)
        }
      })
    return () => { active = false }
  }, [periodYear, periodMonth, previousPeriod.year, previousPeriod.month, periodReady, reloadVersion])

  const expenses = useMemo(() => transactions.filter(transaction => transaction.type === 'Expense'), [transactions])
  const totalExpenses = useMemo(() => expenses.reduce((total, transaction) => total + transaction.amount, 0), [expenses])
  const hasPreviousMonthExpenses = previousTransactions.some(transaction => transaction.type === 'Expense')
  const useLastExpenseFallback = !hasPreviousMonthExpenses && lastExpenseTransactions.length > 0
  const comparisonTransactions = useLastExpenseFallback
    ? lastExpenseTransactions
    : previousTransactions
  const previousCategoryTotals = useMemo(() => groupExpensesByCategory(comparisonTransactions), [comparisonTransactions])
  const previousTotalExpenses = useMemo(
    () => [...previousCategoryTotals.values()].reduce((total, category) => total + category.amount, 0),
    [previousCategoryTotals],
  )
  const expenseChange = totalExpenses - previousTotalExpenses
  const expenseChangePercentage = previousTotalExpenses > 0 ? expenseChange / previousTotalExpenses * 100 : null
  const categoryColors = getCategoryColors(categoryMetadata)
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
  const groupedCategories: CategoryExpenseSummary[] = [...grouped.entries()]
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
  const categories: CategoryExpense[] = groupedCategories.map(category => ({
    ...category,
    color: categoryColors.get(category.id) ?? '#704083',
  }))
  const categoryChanges = useMemo(() => {
    const currentById = new Map(categories.map(category => [category.id, category]))
    const categoryIds = new Set([...currentById.keys(), ...previousCategoryTotals.keys()])
    return [...categoryIds]
      .map(id => {
        const current = currentById.get(id)
        const previous = previousCategoryTotals.get(id)
        const currentAmount = current?.amount ?? 0
        const previousAmount = previous?.amount ?? 0
        return {
          id,
          name: current?.name ?? previous?.name ?? 'Category',
          currentAmount,
          previousAmount,
          change: currentAmount - previousAmount,
        }
      })
      .filter(category => category.change !== 0)
      .sort((first, second) => Math.abs(second.change) - Math.abs(first.change))
      .slice(0, 3)
  }, [categories, previousCategoryTotals])
  const selectedCategory = categories.find(category => category.id === selectedCategoryId) ?? null
  const selectedCategoryTransactions = useMemo(() => {
    if (!selectedCategoryId) return []
    return transactions
      .filter(transaction => transaction.type === 'Expense'
        && (transaction.categoryId || transaction.categoryName) === selectedCategoryId)
      .sort((first, second) => new Date(second.date).getTime() - new Date(first.date).getTime())
  }, [transactions, selectedCategoryId])
  const selectedTransactionsByDay = useMemo(() => selectedCategoryTransactions.reduce<{ day: string; items: Transaction[] }[]>(
    (groups, transaction) => {
      const day = transaction.date.slice(0, 10)
      const last = groups[groups.length - 1]
      if (last?.day === day) last.items.push(transaction)
      else groups.push({ day, items: [transaction] })
      return groups
    },
    [],
  ), [selectedCategoryTransactions])

  const periodDate = new Date(period.year, period.month - 1, 1)
  const expenseComparisonText = previousTotalExpenses === 0
    ? totalExpenses === 0
      ? 'No expenses in either period'
      : 'No expenses in the comparison period'
    : expenseChangePercentage === null
      ? 'No previous data'
      : expenseChangePercentage === 0
        ? 'No change'
        : `${expenseChangePercentage > 0 ? '+' : ''}${expenseChangePercentage.toFixed(1)}% vs ${
          useLastExpenseFallback ? 'previous month with expenses' : 'previous month'
        }`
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
    setUpdating(true)
    setPeriod(current => shiftMonth(current, direction))
  }

  function openEditTransaction(transaction: Transaction) {
    setTransactionError('')
    setEditingTransaction(transaction)
    setConfirmingDelete(false)
    setTransactionForm({
      accountId: transaction.accountId,
      categoryId: transaction.categoryId,
      amount: formatDecimalInput(transaction.amount),
      type: transaction.type,
      date: transaction.date.slice(0, 10),
      description: transaction.description ?? '',
    })
  }

  function closeTransactionForm() {
    setEditingTransaction(null)
    setConfirmingDelete(false)
    setTransactionError('')
  }

  function categoryFor(type: Transaction['type'], currentId: string) {
    const options = categoryMetadata.filter(category => category.type === type)
    return options.some(category => category.id === currentId) ? currentId : options[0]?.id ?? ''
  }

  async function saveTransaction(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!editingTransaction || transactionSaving) return

    const amount = Number(transactionForm.amount.trim().replace(',', '.'))
    if (!accounts.some(account => account.id === transactionForm.accountId)
      || !categoryMetadata.some(category => category.id === transactionForm.categoryId && category.type === transactionForm.type)
      || !transactionForm.date
      || !Number.isFinite(amount)
      || amount <= 0) {
      setTransactionError('Enter valid transaction details.')
      return
    }

    setTransactionSaving(true)
    setTransactionError('')
    try {
      await apiMutation<Transaction>(`transactions/${editingTransaction.id}`, 'PUT', {
        accountId: transactionForm.accountId,
        categoryId: transactionForm.categoryId,
        amount,
        type: transactionForm.type,
        date: `${transactionForm.date}T12:00:00Z`,
        description: transactionForm.description,
      })
      closeTransactionForm()
      setError('')
      setUpdating(true)
      setReloadVersion(current => current + 1)
    } catch (requestError) {
      setTransactionError(requestError instanceof Error ? requestError.message : 'Unable to update the transaction.')
    } finally {
      setTransactionSaving(false)
    }
  }

  async function deleteTransaction() {
    if (!editingTransaction || transactionSaving) return
    setTransactionSaving(true)
    setTransactionError('')
    try {
      await apiMutation<void>(`transactions/${editingTransaction.id}`, 'DELETE')
      closeTransactionForm()
      setError('')
      setUpdating(true)
      setReloadVersion(current => current + 1)
    } catch (requestError) {
      setConfirmingDelete(false)
      setTransactionError(requestError instanceof Error ? requestError.message : 'Unable to delete the transaction.')
    } finally {
      setTransactionSaving(false)
    }
  }

  const logout = () => logoutAndExit(onLogout)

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

      {busy && !hasLoadedSummary && <p role="status">Loading your summary...</p>}
      {error && <p className="error" role="alert">{error}</p>}
      {updating && hasLoadedSummary && <p className="summary-updating" role="status">Updating summary...</p>}
      {!busy && hasLoadedSummary && (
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

          <section className="summary-comparison" aria-labelledby="summary-comparison-title">
            <div className="dashboard-section-title">
              <h3 id="summary-comparison-title">
                Compared with {useLastExpenseFallback ? 'previous month with expenses' : 'previous month'}
              </h3>
            </div>
            <div className="summary-comparison__content">
              <div className="summary-comparison__total">
                <span>Total expense change</span>
                <strong className={expenseChange > 0
                  ? 'summary-comparison__change--increase'
                  : expenseChange < 0
                    ? 'summary-comparison__change--decrease'
                    : ''}>
                  {expenseChange > 0 ? '+' : expenseChange < 0 ? '−' : ''}{money.format(Math.abs(expenseChange))}
                </strong>
                <small>{expenseComparisonText}</small>
              </div>
              {categoryChanges.length > 0 && (
                <div className="summary-comparison__categories">
                  <h4>Largest category changes</h4>
                  <ul>
                    {categoryChanges.map(category => {
                      const changePercentage = category.previousAmount > 0
                        ? category.change / category.previousAmount * 100
                        : null
                      return (
                        <li key={category.id}>
                          <span>{category.name}</span>
                          <strong className={category.change > 0
                            ? 'summary-comparison__change--increase'
                            : 'summary-comparison__change--decrease'}>
                            {category.change > 0 ? '+' : '−'}{money.format(Math.abs(category.change))}
                          </strong>
                          <small>
                            {changePercentage === null
                              ? 'New'
                              : `${changePercentage > 0 ? '+' : ''}${changePercentage.toFixed(0)}%`}
                          </small>
                        </li>
                      )
                    })}
                  </ul>
                </div>
              )}
            </div>
          </section>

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
                        onBlur={() => setHoveredCategory(null)}
                        role="button"
                        tabIndex={0}
                        aria-label={`Show ${category.name} transactions`}
                        aria-pressed={selectedCategoryId === category.id}
                        onFocus={() => setHoveredCategory(category)}
                        onClick={() => setSelectedCategoryId(category.id)}
                        onKeyDown={event => {
                          if (event.key === 'Enter' || event.key === ' ') {
                            event.preventDefault()
                            setSelectedCategoryId(category.id)
                          }
                        }}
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
                      <button
                        type="button"
                        className={selectedCategoryId === category.id
                          ? 'category-list__button category-list__button--selected'
                          : 'category-list__button'}
                        aria-pressed={selectedCategoryId === category.id}
                        onClick={() => setSelectedCategoryId(current => current === category.id ? null : category.id)}
                      >
                        <i style={{ backgroundColor: category.color, color: category.color }} aria-hidden="true" />
                        <span className="category-list__name">{category.name}</span>
                        <strong>{category.percentage.toFixed(1)}%</strong>
                        <small>{money.format(category.amount)}</small>
                      </button>
                    </li>
                  ))}
                </ul>
              </div>
            ) : <p className="dashboard-empty">There are no expenses recorded this month.</p>}
            {selectedCategory && (
              <section className="summary-category-detail" aria-labelledby="summary-category-detail-title">
                <div className="summary-category-detail__header">
                  <h4 id="summary-category-detail-title">{selectedCategory.name} transactions</h4>
                  <button type="button" onClick={() => setSelectedCategoryId(null)}>Clear selection</button>
                </div>
                <div className="transaction-list">
                  {selectedTransactionsByDay.map(({ day, items }) => {
                    const dayTotal = items.reduce((total, transaction) => total - transaction.amount, 0)
                    return (
                      <div className="transaction-day" key={day}>
                        <div className="transaction-day-header">
                          <strong>{transactionDay.format(new Date(`${day}T12:00:00`))}</strong>
                          <strong className="expense">{money.format(dayTotal)}</strong>
                        </div>
                        <div className="transaction-day-card">
                          {items.map(transaction => {
                            const category = categoryMetadata.find(item => item.id === transaction.categoryId)
                            return (
                              <div
                                className="transaction-row"
                                key={transaction.id}
                                role="button"
                                tabIndex={0}
                                aria-label={`Edit ${transaction.categoryName} transaction`}
                                onClick={() => openEditTransaction(transaction)}
                                onKeyDown={event => {
                                  if (event.key === 'Enter' || event.key === ' ') {
                                    event.preventDefault()
                                    openEditTransaction(transaction)
                                  }
                                }}
                              >
                                <span className="transaction-icon">
                                  <CategoryIcon name={getCategoryIconName(category ?? {
                                    name: transaction.categoryName,
                                    type: 'Expense',
                                  })} />
                                </span>
                                <div>
                                  <strong>{transaction.categoryName}</strong>
                                  <small>{transaction.description || 'No description'} · {transaction.accountName || 'Account'}</small>
                                </div>
                                <strong className="expense">-{money.format(transaction.amount)}</strong>
                              </div>
                            )
                          })}
                        </div>
                      </div>
                    )
                  })}
                </div>
              </section>
            )}
          </section>
        </>
      )}
      {editingTransaction && (
        <TransactionFormModal
          key={editingTransaction.id}
          accounts={accounts}
          categories={categoryMetadata}
          form={transactionForm}
          isEditing
          saving={transactionSaving}
          error={transactionError}
          onFieldChange={(field, value) => setTransactionForm(current => ({ ...current, [field]: value }))}
          onTypeChange={type => setTransactionForm(current => ({
            ...current,
            type,
            categoryId: categoryFor(type, current.categoryId),
          }))}
          onSubmit={saveTransaction}
          onClose={closeTransactionForm}
          onDelete={() => setConfirmingDelete(true)}
        />
      )}
      {confirmingDelete && editingTransaction && (
        <ConfirmDialog
          title="Delete transaction?"
          message="This transaction will be permanently deleted. This action cannot be undone."
          confirmLabel="Delete transaction"
          busy={transactionSaving}
          onConfirm={() => void deleteTransaction()}
          onCancel={() => setConfirmingDelete(false)}
        />
      )}
    </div>
  )
}
