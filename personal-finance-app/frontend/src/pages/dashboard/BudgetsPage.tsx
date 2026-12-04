import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { apiMutation, apiRequest, apiRequestAllPages } from '../../api/client'
import type { PagedResponse } from '../../api/client'
import { authRequest } from '../auth/auth'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import { CategoryIcon } from './CategoryIcon'
import { getCategoryIconName } from './categoryIcons'
import MainNavigation from './MainNavigation'
import MonthPicker from './MonthPicker'
import '../../styles/accounts.css'
import '../../styles/budgets.css'
import '../../styles/dashboard.css'

type Budget = {
  id: string
  categoryId: string
  categoryName: string
  month: number
  year: number
  limitAmount: number
}

type Category = {
  id: string
  name: string
  type: 'Income' | 'Expense'
  icon?: string
}

type Transaction = {
  categoryId: string
  amount: number
  date: string
}

type BudgetCategoryFilter = 'All' | 'Budgeted' | 'No budget'

const money = new Intl.NumberFormat('en-GB', { style: 'currency', currency: 'EUR' })
const monthName = new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' })
const apiErrorTranslations: Record<string, string> = {
  'A sessão terminou. Entra novamente.': 'Your session has expired. Please sign in again.',
  'Não foi possível contactar o servidor. Tenta novamente.': 'Unable to reach the server. Please try again.',
  'Não foi possível concluir o pedido. Tenta novamente.': 'Unable to complete the request. Please try again.',
  'Já existe um orçamento para esta categoria neste mês.': 'A budget already exists for this category this month.',
  'Categoria de despesa não encontrada.': 'Expense category not found.',
  'Orçamento ou categoria de despesa não encontrada.': 'Budget or expense category not found.',
}

function getBudgetErrorMessage(error: unknown, fallback: string) {
  if (!(error instanceof Error)) return fallback
  return apiErrorTranslations[error.message] ?? error.message
}

export default function BudgetsPage({
  user,
  onNavigate,
  onLogout,
}: {
  user: User
  onNavigate: (page: AuthPageMode) => void
  onLogout: () => void
}) {
  const today = new Date()
  const [period, setPeriod] = useState({
    year: today.getFullYear(),
    month: today.getMonth() + 1,
  })
  const [periodReady, setPeriodReady] = useState(false)
  const [budgets, setBudgets] = useState<Budget[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [categoryFilter, setCategoryFilter] = useState<BudgetCategoryFilter>('All')
  const [spentByCategory, setSpentByCategory] = useState<Record<string, number>>({})
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')
  const [reloadVersion, setReloadVersion] = useState(0)
  const [editingBudget, setEditingBudget] = useState<Budget | null>(null)
  const [formCategory, setFormCategory] = useState<Category | null>(null)
  const [formAmount, setFormAmount] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const periodDate = new Date(period.year, period.month - 1, 1)
  const periodStart = `${period.year}-${String(period.month).padStart(2, '0')}-01`
  const periodEnd = `${period.year}-${String(period.month).padStart(2, '0')}-${String(new Date(period.year, period.month, 0).getDate()).padStart(2, '0')}`
  const currentMonth = { year: today.getFullYear(), month: today.getMonth() + 1 }

  useEffect(() => {
    let active = true
    apiRequest<PagedResponse<Transaction>>('transactions', {
      sortBy: 'Date',
      sortDirection: 'Desc',
      page: 1,
      pageSize: 1,
    })
      .then(result => {
        if (!active) return
        const latestTransaction = result.items[0]
        if (latestTransaction) {
          const latestDate = new Date(latestTransaction.date)
          const latestMonth = {
            year: latestDate.getUTCFullYear(),
            month: latestDate.getUTCMonth() + 1,
          }
          setPeriod(latestMonth)
        }
        setPeriodReady(true)
      })
      .catch(requestError => {
        if (active) {
          setError(getBudgetErrorMessage(requestError, 'Unable to load budgets.'))
          setBusy(false)
        }
      })
    return () => { active = false }
  }, [])

  useEffect(() => {
    if (!periodReady) return
    let active = true
    Promise.all([
      apiRequest<Budget[]>('budgets', period),
      apiRequest<Category[]>('categories'),
      apiRequestAllPages<Transaction>('transactions', {
        from: periodStart,
        to: periodEnd,
        type: 'Expense',
      }),
    ])
      .then(([loadedBudgets, loadedCategories, transactions]) => {
        if (!active) return
        setBudgets(loadedBudgets)
        setCategories(loadedCategories.filter(category => category.type === 'Expense'))
        setSpentByCategory(transactions.reduce<Record<string, number>>((totals, transaction) => {
          totals[transaction.categoryId] = (totals[transaction.categoryId] ?? 0) + transaction.amount
          return totals
        }, {}))
      })
      .catch(requestError => {
        if (active) {
          setError(getBudgetErrorMessage(requestError, 'Unable to load budgets.'))
        }
      })
      .finally(() => {
        if (active) setBusy(false)
      })
    return () => {
      active = false
    }
  }, [period, periodStart, periodEnd, reloadVersion, periodReady])

  const budgetByCategory = new Map(budgets.map(budget => [budget.categoryId, budget]))
  const totalBudget = budgets.reduce((total, budget) => total + budget.limitAmount, 0)
  const spentWithinBudgets = budgets.reduce(
    (total, budget) => total + (spentByCategory[budget.categoryId] ?? 0),
    0,
  )
  const budgetUsagePercentage = totalBudget > 0 ? spentWithinBudgets / totalBudget * 100 : null
  const budgetRemainingPercentage = totalBudget > 0 ? (totalBudget - spentWithinBudgets) / totalBudget * 100 : null
  const nextDisabled = period.year > currentMonth.year
    || (period.year === currentMonth.year && period.month >= currentMonth.month)
  const budgetedCategoryCount = categories.filter(category => budgetByCategory.has(category.id)).length
  const unbudgetedCategoryCount = categories.length - budgetedCategoryCount
  const orderedCategories = [...categories].sort((first, second) => {
    function priority(category: Category) {
      const budget = budgetByCategory.get(category.id)
      if (!budget) return 3
      const percentage = (spentByCategory[category.id] ?? 0) / budget.limitAmount * 100
      if (percentage >= 100) return 0
      if (percentage >= 80) return 1
      return 2
    }

    return priority(first) - priority(second)
      || (spentByCategory[second.id] ?? 0) - (spentByCategory[first.id] ?? 0)
      || first.name.localeCompare(second.name)
  })
  const visibleCategories = orderedCategories.filter(category => {
    if (categoryFilter === 'Budgeted') return budgetByCategory.has(category.id)
    if (categoryFilter === 'No budget') return !budgetByCategory.has(category.id)
    return true
  })

  function changeMonth(direction: -1 | 1) {
    setError('')
    setPeriod(current => {
      const next = new Date(current.year, current.month - 1 + direction, 1)
      return { year: next.getFullYear(), month: next.getMonth() + 1 }
    })
  }

  function openBudgetForm(category: Category) {
    const budget = budgetByCategory.get(category.id) ?? null
    setFormCategory(category)
    setEditingBudget(budget)
    setFormAmount(budget ? budget.limitAmount.toFixed(2) : '')
    setFormError('')
  }

  async function saveBudget(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!formCategory) return

    const normalizedAmount = formAmount.trim().replace(',', '.')
    if (!/^\d+(?:\.\d{1,2})?$/.test(normalizedAmount) || Number(normalizedAmount) <= 0) {
      setFormError('Enter a positive amount with no more than two decimal places.')
      return
    }

    setSaving(true)
    setFormError('')
    try {
      const request = {
        categoryId: formCategory.id,
        month: period.month,
        year: period.year,
        limitAmount: Number(normalizedAmount),
      }
      await apiMutation<Budget>(
        editingBudget ? `budgets/${editingBudget.id}` : 'budgets',
        editingBudget ? 'PUT' : 'POST',
        request,
      )
      setFormCategory(null)
      setEditingBudget(null)
      setBusy(true)
      setError('')
      setReloadVersion(version => version + 1)
    } catch (requestError) {
      setFormError(getBudgetErrorMessage(requestError, 'Unable to save the budget.'))
    } finally {
      setSaving(false)
    }
  }

  async function logout() {
    try {
      await authRequest<void>('logout')
    } finally {
      onLogout()
    }
  }

  return (
    <div className="dashboard budgets-page">
      <header className="dashboard-header">
        <div>
          <span className="eyebrow">PERSONAL FINANCE</span>
          <h2 id="form-title">Budgets, {user.name}.</h2>
          <p className="subtitle">Track your spending against monthly limits.</p>
        </div>
        <button className="dashboard-logout" onClick={logout}>Sign out</button>
      </header>
      <MainNavigation page="budgets" onNavigate={onNavigate} />

      {busy && <p role="status">Loading budgets...</p>}
      {error && <p className="error" role="alert">{error}</p>}
      {!busy && !error && (
        <>
          <section className="budget-summary" aria-label="Budget summary">
            <article className="budget-summary__highlight">
              <span>Total budget</span>
              <strong>{money.format(totalBudget)}</strong>
            </article>
            <article>
              <span>Spent in budgeted categories</span>
              <strong>{money.format(spentWithinBudgets)}</strong>
              <small>
                {budgetUsagePercentage === null
                  ? 'Set budgets to calculate usage'
                  : `${budgetUsagePercentage.toFixed(1)}% of budget used`}
              </small>
            </article>
            <article>
              <span>Available</span>
              <strong>{money.format(totalBudget - spentWithinBudgets)}</strong>
              <small>
                {budgetRemainingPercentage === null
                  ? 'Set budgets to calculate remaining amount'
                  : budgetRemainingPercentage >= 0
                    ? `${budgetRemainingPercentage.toFixed(1)}% remaining`
                    : `${Math.abs(budgetRemainingPercentage).toFixed(1)}% over budget`}
              </small>
            </article>
          </section>

          <MonthPicker
            monthLabel={monthName.format(periodDate)}
            onMonthChange={changeMonth}
            nextDisabled={nextDisabled}
          />

          <section className="dashboard-section">
            <div className="dashboard-section-title">
              <h3>Expense categories <span className="section-count">{categories.length}</span></h3>
            </div>
            {categories.length > 0 ? (
              <>
                <div className="budget-category-filters" role="group" aria-label="Filter expense categories">
                  {([
                    { value: 'All', count: categories.length },
                    { value: 'Budgeted', count: budgetedCategoryCount },
                    { value: 'No budget', count: unbudgetedCategoryCount },
                  ] as const).map(filter => (
                    <button
                      key={filter.value}
                      type="button"
                      className={categoryFilter === filter.value ? 'budget-category-filter budget-category-filter--active' : 'budget-category-filter'}
                      aria-pressed={categoryFilter === filter.value}
                      onClick={() => setCategoryFilter(filter.value)}
                    >
                      {filter.value}<span>{filter.count}</span>
                    </button>
                  ))}
                </div>
                {visibleCategories.length > 0 ? (
                  <div className="budget-list">
                    {visibleCategories.map(category => {
                      const budget = budgetByCategory.get(category.id)
                      const spent = spentByCategory[category.id] ?? 0
                      const percentage = budget ? spent / budget.limitAmount * 100 : 0
                      const status = percentage >= 100 ? 'exceeded' : percentage >= 80 ? 'near' : 'normal'
                      return (
                        <article className="budget-row" key={category.id}>
                          <div className="budget-row__header">
                            <div className="budget-row__category">
                              <span className="budget-row__icon" aria-hidden="true">
                                <CategoryIcon name={getCategoryIconName(category)} />
                              </span>
                              <h4>{category.name}</h4>
                            </div>
                            <button
                              type="button"
                              className={budget ? 'budget-row__action--edit' : 'budget-row__action--set'}
                              aria-label={budget ? `Edit ${category.name} budget` : `Set ${category.name} budget`}
                              title={budget ? `Edit ${category.name} budget` : undefined}
                              onClick={() => openBudgetForm(category)}
                            >
                              {budget ? (
                                <svg viewBox="0 0 24 24" aria-hidden="true">
                                  <path d="m4 16.5-.8 3.8 3.8-.8L18.6 7.9a2 2 0 0 0-2.8-2.8L4 16.5Z" />
                                  <path d="m14.4 6.4 3.2 3.2" />
                                </svg>
                              ) : 'Set budget'}
                            </button>
                          </div>
                          {budget ? (
                            <>
                              <div
                                className={`budget-progress budget-progress--${status}`}
                                role="progressbar"
                                aria-label={`${category.name} budget`}
                                aria-valuemin={0}
                                aria-valuemax={100}
                                aria-valuenow={Math.min(percentage, 100)}
                                aria-valuetext={`${money.format(spent)} de ${money.format(budget.limitAmount)}`}
                              >
                                <span style={{ width: `${Math.min(percentage, 100)}%` }} />
                              </div>
                              <div className="budget-row__details">
                                <span>{money.format(spent)} de {money.format(budget.limitAmount)}</span>
                                <span className={`budget-row__status budget-row__status--${status}`}>
                                  {status === 'exceeded'
                                    ? 'Budget exceeded'
                                    : status === 'near'
                                      ? 'Approaching limit'
                                      : 'Within limit'}
                                  {' · '}{Math.round(percentage)}%
                                </span>
                              </div>
                            </>
                          ) : (
                            <p className="budget-row__no-budget">
                              {money.format(spent)} spent · No budget set
                            </p>
                          )}
                            </article>
                          )
                    })}
                  </div>
                ) : (
                  <div className="budget-filter-empty">
                    <p>{categoryFilter === 'Budgeted' ? 'No budgets set for this month yet.' : 'All categories have budgets for this month.'}</p>
                    <button type="button" onClick={() => setCategoryFilter('All')}>Show all categories</button>
                  </div>
                )}
              </>
            ) : (
              <p className="dashboard-empty">No expense categories yet.</p>
            )}
          </section>
        </>
      )}

      {formCategory && (
        <div
          className="account-modal"
          role="presentation"
          onMouseDown={event => {
            if (event.target === event.currentTarget && !saving) {
              setFormCategory(null)
              setEditingBudget(null)
            }
          }}
        >
          <div className="account-modal__dialog" role="dialog" aria-modal="true" aria-labelledby="budget-form-title">
            <div className="account-modal__header">
              <div>
                <h3 id="budget-form-title">{editingBudget ? 'Edit budget' : 'Set budget'}</h3>
                <p>{formCategory.name} · {monthName.format(periodDate)}</p>
              </div>
              <button
                type="button"
                className="account-modal__close"
                aria-label="Close form"
                onClick={() => {
                  setFormCategory(null)
                  setEditingBudget(null)
                }}
                disabled={saving}
              >
                ×
              </button>
            </div>
            <form className="account-form budget-form" onSubmit={event => void saveBudget(event)}>
              <div className="field">
                <label htmlFor="budget-limit">Monthly limit (€)</label>
                <input
                  id="budget-limit"
                  inputMode="decimal"
                  value={formAmount}
                  onChange={event => setFormAmount(event.target.value)}
                  placeholder="e.g. 200.00"
                  required
                />
              </div>
              {formError && <p className="error" role="alert">{formError}</p>}
              <div className="account-modal__footer">
                <button
                  type="button"
                  className="account-modal__cancel"
                  onClick={() => {
                    setFormCategory(null)
                    setEditingBudget(null)
                  }}
                  disabled={saving}
                >
                  Cancel
                </button>
                <button className="submit account-form__submit" type="submit" disabled={saving}>
                  {saving ? 'Saving...' : 'Save budget'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  )
}
