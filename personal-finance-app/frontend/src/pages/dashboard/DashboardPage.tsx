import { useEffect, useRef, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import { apiMutation, apiRequest, apiRequestAllPages } from '../../api/client'
import type { PagedResponse } from '../../api/client'
import { authRequest } from '../auth/auth'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import MainNavigation from './MainNavigation'
import { groupAccountsByType } from './accountTypes'
import ConfirmDialog from './ConfirmDialog'
import type { AccountType } from './accountTypes'
import GoalProgressBar from './GoalProgressBar'
import { goalProgress, nextGoal } from './goals'
import type { Goal } from './goals'
import MonthPicker from './MonthPicker'
import '../../styles/dashboard.css'
import '../../styles/accounts.css'
import '../../styles/goals.css'

type Summary = {
  totalBalance: number
  monthlyExpenses: number
  totalBudget: number
  budgetedExpenses: number
  budgetUsagePercentage: number
}

type Transaction = {
  id: string
  accountId: string
  accountName: string
  categoryId: string
  categoryName: string
  amount: number
  type: 'Income' | 'Expense'
  date: string
  description?: string
}

type Account = { id: string; name: string; type: AccountType }
type Category = { id: string; name: string; type: 'Income' | 'Expense'; icon?: string }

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

const categoryIconOptions = [
  'receipt', 'home', 'cart', 'car', 'ticket', 'book', 'gift', 'lipstick', 'palette',
  'plane', 'medical', 'monitor', 'briefcase', 'coins', 'wallet', 'paw', 'coffee', 'package',
]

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

function CategoryIcon({ name }: { name: string }) {
  const icon = legacyCategoryIcons[name] ?? name
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      {categoryIconShapes[icon] ?? categoryIconShapes.package}
    </svg>
  )
}

function categoryIconFor(category: Category) {
  if (category.icon) return legacyCategoryIcons[category.icon] ?? category.icon
  const name = category.name.toLowerCase()
  return categoryIconMatchers.find(({ keywords }) => keywords.some(keyword => name.includes(keyword)))?.icon
    ?? (category.type === 'Income' ? 'wallet' : 'receipt')
}

function transactionIconFor(transaction: Transaction, categories: Category[]) {
  const category = categories.find(item => item.id === transaction.categoryId)
  return categoryIconFor(category ?? {
    id: transaction.categoryId,
    name: transaction.categoryName,
    type: transaction.type,
  })
}

const money = new Intl.NumberFormat('pt-PT', { style: 'currency', currency: 'EUR' })
const date = new Intl.DateTimeFormat('pt-PT', { day: '2-digit', month: 'short' })
const monthName = new Intl.DateTimeFormat('en-GB', { month: 'long', year: 'numeric' })
const chartMonthNames = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']

function formatDateForEntry(isoDate: string) {
  const match = /^(\d{4})-(\d{2})-(\d{2})/.exec(isoDate)
  return match ? `${match[3]}/${match[2]}/${match[1]}` : ''
}

function parseDateEntry(value: string) {
  const match = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(value)
  if (!match) return ''

  const day = Number(match[1])
  const month = Number(match[2])
  const year = Number(match[3])
  const parsedDate = new Date(0)
  parsedDate.setUTCFullYear(year, month - 1, day)
  if (parsedDate.getUTCFullYear() !== year
    || parsedDate.getUTCMonth() !== month - 1
    || parsedDate.getUTCDate() !== day) return ''

  return `${match[3]}-${match[2]}-${match[1]}`
}

const PAGE_SIZE = 20
const sortOptions = {
  'date-desc': { label: 'Most recent', sortBy: 'Date', sortDirection: 'Desc' },
  'date-asc': { label: 'Oldest', sortBy: 'Date', sortDirection: 'Asc' },
  'amount-desc': { label: 'Highest amount', sortBy: 'Amount', sortDirection: 'Desc' },
  'amount-asc': { label: 'Lowest amount', sortBy: 'Amount', sortDirection: 'Asc' },
  'description-asc': { label: 'Description A–Z', sortBy: 'Description', sortDirection: 'Asc' },
} as const
type SortKey = keyof typeof sortOptions
const emptyFilters = { categoryId: '', accountId: '', type: '', minAmount: '', maxAmount: '' }
type ListResult = { key: string; data?: PagedResponse<Transaction>; error?: string }

export default function DashboardPage({
  user,
  onNavigate,
  onLogout,
}: {
  user: User
  onNavigate: (page: AuthPageMode) => void
  onLogout: () => void
}) {
  const [summary, setSummary] = useState<Summary | null>(null)
  const [filters, setFilters] = useState(emptyFilters)
  const [sort, setSort] = useState<SortKey>('date-desc')
  const [page, setPage] = useState(1)
  const [listResult, setListResult] = useState<ListResult | null>(null)
  const [chartTransactions, setChartTransactions] = useState<Transaction[]>([])
  const [accounts, setAccounts] = useState<Account[]>([])
  const [categories, setCategories] = useState<Category[]>([])
  const [goals, setGoals] = useState<Goal[]>([])
  const [latestTransactionMonth, setLatestTransactionMonth] = useState<{ year: number; month: number } | null>(null)
  const [editingTransaction, setEditingTransaction] = useState<Transaction | null>(null)
  const [transactionFormOpen, setTransactionFormOpen] = useState(false)
  const [confirmingDelete, setConfirmingDelete] = useState(false)
  const [transactionForm, setTransactionForm] = useState({
    accountId: '',
    categoryId: '',
    amount: '',
    type: 'Expense' as Transaction['type'],
    date: '',
    description: '',
  })
  const [transactionSaving, setTransactionSaving] = useState(false)
  const [transactionError, setTransactionError] = useState('')
  const [dateText, setDateText] = useState('')
  const transactionDatePicker = useRef<HTMLInputElement>(null)
  const [addingCategory, setAddingCategory] = useState(false)
  const [categoryName, setCategoryName] = useState('')
  const [categoryType, setCategoryType] = useState<Category['type']>('Expense')
  const [selectedCategoryIcon, setSelectedCategoryIcon] = useState('receipt')
  const [categorySaving, setCategorySaving] = useState(false)
  const [categoryError, setCategoryError] = useState('')
  const [categoryToDelete, setCategoryToDelete] = useState<Category | null>(null)
  const [categoryDeleting, setCategoryDeleting] = useState(false)
  const [categoryDeleteError, setCategoryDeleteError] = useState('')
  const currentDate = new Date()
  const [period, setPeriod] = useState({
    year: currentDate.getFullYear(),
    month: currentDate.getMonth() + 1,
  })
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')

  useEffect(() => {
    const firstChartMonth = new Date(period.year, period.month - 6, 1)
    const { end: periodEnd } = periodRange(period)
    const chartStart = `${firstChartMonth.getFullYear()}-${String(firstChartMonth.getMonth() + 1).padStart(2, '0')}-01`
    Promise.all([
      apiRequest<Summary>('summary/monthly', period),
      apiRequestAllPages<Transaction>('transactions', { from: chartStart, to: periodEnd }),
      apiRequest<Account[]>('accounts'),
      apiRequest<Category[]>('categories'),
      // As metas sao um extra: se falharem, o resto do Home continua a funcionar.
      apiRequest<Goal[]>('goals').catch(() => [] as Goal[]),
      apiRequest<PagedResponse<Transaction>>('transactions', {
        sortBy: 'Date',
        sortDirection: 'Desc',
        page: 1,
        pageSize: 1,
      }),
    ])
      .then(([monthlySummary, historyTransactions, loadedAccounts, loadedCategories, loadedGoals, latestTransactions]) => {
        const latestTransaction = latestTransactions.items[0]
        if (latestTransaction) {
          const latestDate = new Date(latestTransaction.date)
          setLatestTransactionMonth({
            year: latestDate.getUTCFullYear(),
            month: latestDate.getUTCMonth() + 1,
          })
        } else {
          setLatestTransactionMonth(null)
        }

        const hasPeriodTransactions = historyTransactions.some(transaction => {
          const transactionDate = new Date(transaction.date)
          return transactionDate.getUTCFullYear() === period.year && transactionDate.getUTCMonth() + 1 === period.month
        })
        if (!hasPeriodTransactions && historyTransactions.length > 0) {
          const latestTransaction = historyTransactions.reduce((latest, transaction) =>
            new Date(transaction.date) > new Date(latest.date) ? transaction : latest)
          const latestDate = new Date(latestTransaction.date)
          const latestPeriod = {
            year: latestDate.getUTCFullYear(),
            month: latestDate.getUTCMonth() + 1,
          }
          if (latestPeriod.year !== period.year || latestPeriod.month !== period.month) {
            setPeriod(latestPeriod)
            return
          }
        }
        setSummary(monthlySummary)
        setChartTransactions(historyTransactions)
        setAccounts(loadedAccounts)
        setCategories(loadedCategories)
        setGoals(loadedGoals)
      })
      .catch((requestError) => {
        setError(requestError instanceof Error ? requestError.message : 'Unable to load your overview.')
      })
      .finally(() => setBusy(false))
  }, [period])

  // Lista do mes: paginada, filtrada e ordenada no servidor.
  const { start: periodStart, end: periodEnd } = periodRange(period)
  const listQuery: Record<string, string | number> = {
    from: periodStart,
    to: periodEnd,
    sortBy: sortOptions[sort].sortBy,
    sortDirection: sortOptions[sort].sortDirection,
    page,
    pageSize: PAGE_SIZE,
  }
  if (filters.categoryId) listQuery.categoryId = filters.categoryId
  if (filters.accountId) listQuery.accountId = filters.accountId
  if (filters.type) listQuery.type = filters.type
  if (filters.minAmount.trim()) listQuery.minAmount = filters.minAmount.trim().replace(',', '.')
  if (filters.maxAmount.trim()) listQuery.maxAmount = filters.maxAmount.trim().replace(',', '.')
  const listKey = JSON.stringify(listQuery)

  useEffect(() => {
    let active = true
    const query = JSON.parse(listKey) as Record<string, string | number>
    // Pequena espera para nao pedir a cada tecla nos campos de montante.
    const timer = window.setTimeout(() => {
      apiRequest<PagedResponse<Transaction>>('transactions', query)
        .then(data => {
          if (!active) return
          if (data.items.length === 0 && data.page > 1 && data.totalPages > 0) {
            setPage(data.totalPages)
            return
          }
          setListResult({ key: listKey, data })
        })
        .catch(requestError => {
          if (active) setListResult({
            key: listKey,
            error: requestError instanceof Error ? requestError.message : 'Unable to load transactions.',
          })
        })
    }, 250)
    return () => {
      active = false
      window.clearTimeout(timer)
    }
  }, [listKey, period])

  const listLoading = listResult?.key !== listKey
  const transactions = listResult?.data?.items ?? []
  const totalPages = listResult?.data?.totalPages ?? 0
  const totalCount = listResult?.data?.totalCount ?? 0
  const hasFilters = Object.values(filters).some(Boolean)
  const accountGroups = groupAccountsByType(accounts)
  const updateFilter = (name: keyof typeof emptyFilters, value: string) => {
    setFilters(current => ({ ...current, [name]: value }))
    setPage(1)
  }

  const selectedPeriodKey = `${period.year}-${period.month}`
  const chartMonths = Array.from({ length: 6 }, (_, index) => {
    const month = new Date(period.year, period.month - 6 + index, 1)
    const key = `${month.getFullYear()}-${month.getMonth() + 1}`
    const monthTransactions = chartTransactions.filter(transaction => {
      const transactionDate = new Date(transaction.date)
      return `${transactionDate.getUTCFullYear()}-${transactionDate.getUTCMonth() + 1}` === key
    })
    return {
      month,
      key,
      income: monthTransactions
        .filter(transaction => transaction.type === 'Income')
        .reduce((total, transaction) => total + transaction.amount, 0),
      expenses: monthTransactions
        .filter(transaction => transaction.type === 'Expense')
        .reduce((total, transaction) => total + transaction.amount, 0),
    }
  })
  const income = chartMonths.find(month => month.key === selectedPeriodKey)?.income ?? 0
  const expenses = chartMonths.find(month => month.key === selectedPeriodKey)?.expenses ?? 0
  const cashFlow = income - expenses
  // Agrupa transacoes consecutivas do mesmo dia (mantem a ordem escolhida).
  const transactionsByDay = transactions.reduce<{ day: string; items: Transaction[] }[]>((groups, transaction) => {
    const day = transaction.date.slice(0, 10)
    const last = groups[groups.length - 1]
    if (last?.day === day) last.items.push(transaction)
    else groups.push({ day, items: [transaction] })
    return groups
  }, [])
  const chartMax = Math.max(...chartMonths.flatMap(month => [month.income, month.expenses]), 1)
  const periodDate = new Date(period.year, period.month - 1, 1)
  const nextDisabled = !latestTransactionMonth
    || period.year > latestTransactionMonth.year
    || (period.year === latestTransactionMonth.year && period.month >= latestTransactionMonth.month)
  const changeMonth = (direction: -1 | 1) => {
    setPage(1)
    setPeriod(current => direction === -1
      ? current.month === 1
        ? { year: current.year - 1, month: 12 }
        : { year: current.year, month: current.month - 1 }
      : current.month === 12
        ? { year: current.year + 1, month: 1 }
        : { year: current.year, month: current.month + 1 })
  }

  // Primeira categoria do tipo indicado (mantem a categoria atual se ainda for valida).
  function categoryFor(type: Transaction['type'], currentId = '') {
    const options = categories.filter(category => category.type === type)
    return options.some(category => category.id === currentId) ? currentId : options[0]?.id ?? ''
  }

  function closeTransactionForm() {
    setTransactionFormOpen(false)
    setEditingTransaction(null)
    setAddingCategory(false)
    setCategoryToDelete(null)
    setCategoryDeleteError('')
  }

  // O formulario de criacao e o mesmo da edicao, comecando com valores por omissao.
  function openCreateTransaction() {
    const today = new Date()
    const isoToday = `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`
    setTransactionError('')
    setAddingCategory(false)
    setEditingTransaction(null)
    setTransactionForm({
      accountId: groupAccountsByType(accounts)[0]?.accounts[0]?.id ?? '',
      categoryId: categoryFor('Expense'),
      amount: '',
      type: 'Expense',
      date: isoToday,
      description: '',
    })
    setDateText(formatDateForEntry(isoToday))
    setTransactionFormOpen(true)
  }

  function openEditTransaction(transaction: Transaction) {
      setTransactionError('')
      setAddingCategory(false)
      setEditingTransaction(transaction)
      setTransactionFormOpen(true)
      const isoDate = transaction.date.slice(0, 10)
      setDateText(formatDateForEntry(isoDate))
      setTransactionForm({
        accountId: transaction.accountId,
        categoryId: transaction.categoryId,
        amount: transaction.amount.toFixed(2).replace('.', ','),
        type: transaction.type,
        date: isoDate,
        description: transaction.description ?? '',
      })
  }

  function openTransactionDatePicker() {
    const picker = transactionDatePicker.current
    if (!picker) return
    if (typeof picker.showPicker === 'function') picker.showPicker()
    else picker.click()
  }

  function openAddCategory() {
    setCategoryName('')
    setCategoryType(transactionForm.type)
    setSelectedCategoryIcon(transactionForm.type === 'Income' ? 'coins' : 'receipt')
    setCategoryError('')
    setAddingCategory(true)
  }

  async function saveCategory(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (categorySaving) return
    const name = categoryName.trim()
    if (!name || name.length > 100) {
      setCategoryError('Enter a category name between 1 and 100 characters.')
      return
    }
    setCategorySaving(true)
    setCategoryError('')
    try {
      const category = await apiMutation<Category>('categories', 'POST', {
        name,
        type: categoryType,
        icon: selectedCategoryIcon,
      })
      setCategories(current => [...current.filter(item => item.id !== category.id), category]
        .sort((a, b) => a.name.localeCompare(b.name)))
      setTransactionForm(form => category.type === form.type
        ? { ...form, categoryId: category.id }
        : form)
      setAddingCategory(false)
    } catch (requestError) {
      setCategoryError(requestError instanceof Error ? requestError.message : 'Unable to create the category.')
    } finally {
      setCategorySaving(false)
    }
  }

  async function deleteCategory() {
    if (!categoryToDelete || categoryDeleting) return
    const category = categoryToDelete
    setCategoryDeleting(true)
    setCategoryDeleteError('')
    try {
      await apiMutation<void>(`categories/${category.id}`, 'DELETE')
      const remainingCategories = categories.filter(item => item.id !== category.id)
      setCategories(remainingCategories)
      setTransactionForm(form => form.categoryId === category.id
        ? { ...form, categoryId: remainingCategories.find(item => item.type === form.type)?.id ?? '' }
        : form)
      setCategoryToDelete(null)
    } catch (requestError) {
      setCategoryDeleteError(requestError instanceof Error ? requestError.message : 'Unable to delete the category.')
    } finally {
      setCategoryDeleting(false)
    }
  }

  async function saveTransaction(event: FormEvent<HTMLFormElement>) {
      event.preventDefault()
      const amount = Number(transactionForm.amount.replace(',', '.'))
      if (!transactionForm.accountId || !categories.some(category => category.id === transactionForm.categoryId && category.type === transactionForm.type) || !transactionForm.date
        || !Number.isFinite(amount) || amount <= 0) {
        setTransactionError('Enter valid transaction details.')
        return
      }
      setTransactionSaving(true)
      setTransactionError('')
      const body = {
        accountId: transactionForm.accountId,
        categoryId: transactionForm.categoryId,
        amount,
        type: transactionForm.type,
        date: `${transactionForm.date}T12:00:00Z`,
        description: transactionForm.description,
      }
      try {
        if (editingTransaction) {
          await apiMutation<Transaction>(`transactions/${editingTransaction.id}`, 'PUT', body)
          setPeriod(current => ({ ...current }))
        } else {
          await apiMutation<Transaction>('transactions', 'POST', body)
          // Mostra o mes da nova transacao, a partir da primeira pagina.
          const [year, month] = transactionForm.date.split('-').map(Number)
          setPage(1)
          setPeriod({ year, month })
        }
        closeTransactionForm()
        setBusy(true)
        window.location.hash = 'dashboard'
      } catch (requestError) {
        setTransactionError(requestError instanceof Error
          ? requestError.message
          : editingTransaction ? 'Unable to update the transaction.' : 'Unable to create the transaction.')
      } finally {
        setTransactionSaving(false)
      }
  }

  async function deleteTransaction(transaction: Transaction) {
      setTransactionSaving(true)
      setTransactionError('')
      try {
        await apiMutation<void>(`transactions/${transaction.id}`, 'DELETE')
        setConfirmingDelete(false)
        closeTransactionForm()
        setBusy(true)
        setPeriod(current => ({ ...current }))
      } catch (requestError) {
        // Mostra o erro no formulario (que continua aberto) em vez de esconder o dashboard.
        setConfirmingDelete(false)
        setTransactionError(requestError instanceof Error ? requestError.message : 'Unable to delete the transaction.')
      } finally {
        setTransactionSaving(false)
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
    <div className="dashboard dashboard--with-fab">
      <header className="dashboard-header">
        <div>
          <span className="eyebrow">PERSONAL FINANCE</span>
          <h2 id="form-title">Good morning, {user.name}.</h2>
          <p className="subtitle">Here is your financial overview.</p>
        </div>
        <button className="dashboard-logout" onClick={logout}>Sign out</button>
      </header>
      <MainNavigation page="dashboard" onNavigate={onNavigate} />
      {busy && <p role="status">Loading your overview...</p>}
      {error && <p className="error" role="alert">{error}</p>}
      {!busy && !error && summary && (
        <>
          <section className="dashboard-stats" aria-label="Financial summary">
            <article className="dashboard-stat dashboard-stat--highlight">
              <span>Total balance</span>
              <strong>{money.format(summary.totalBalance)}</strong>
              <small>Across all accounts</small>
            </article>
            <article className="dashboard-stat">
              <span>{monthName.format(periodDate)} expenses</span>
              <strong>{money.format(summary.monthlyExpenses)}</strong>
              <small>{summary.budgetUsagePercentage.toFixed(0)}% of budget used</small>
            </article>
            <article className="dashboard-stat">
              <span>{monthName.format(periodDate)} budget</span>
              <strong>{money.format(summary.totalBudget)}</strong>
              <small>{money.format(summary.totalBudget - summary.budgetedExpenses)} remaining</small>
            </article>
          </section>
          <HomeGoalCard goals={goals} onOpenGoals={() => onNavigate('goals')} />
          <div className="dashboard-cash-flow">
            <span>{monthName.format(periodDate)} cash flow</span>
            <strong className={cashFlow >= 0 ? 'income' : 'expense'}>{cashFlow >= 0 ? '+' : ''}{money.format(cashFlow)}</strong>
          </div>
          <section className="dashboard-section dashboard-chart-section">
            <div className="dashboard-chart" aria-label="Income and expenses for the last six months">
              <div className="dashboard-chart-header">
                <h3>Income &amp; expenses</h3>
              </div>
              <div className="chart-bars">
                {chartMonths.map(month => (
                  <button
                    className={month.key === selectedPeriodKey ? 'chart-month-group chart-month-group--selected' : 'chart-month-group'}
                    key={month.key}
                    type="button"
                    aria-label={`Select ${chartMonthNames[month.month.getMonth()]} ${month.month.getFullYear()}`}
                    aria-pressed={month.key === selectedPeriodKey}
                    onClick={() => {
                      setPage(1)
                      setPeriod({ year: month.month.getFullYear(), month: month.month.getMonth() + 1 })
                    }}
                  >
                    <div className="chart-pair">
                      <div className="chart-bar chart-bar--income" style={{ height: `${Math.max((month.income / chartMax) * 100, month.income ? 4 : 0)}%` }} title={`Income: ${money.format(month.income)}`} />
                      <div className="chart-bar chart-bar--expense" style={{ height: `${Math.max((month.expenses / chartMax) * 100, month.expenses ? 4 : 0)}%` }} title={`Expenses: ${money.format(month.expenses)}`} />
                    </div>
                    <span className={month.key === selectedPeriodKey ? 'chart-month-label chart-month-label--current' : 'chart-month-label'}>
                      {chartMonthNames[month.month.getMonth()]} {month.month.getFullYear()}
                    </span>
                  </button>
                ))}
              </div>
              <div className="chart-selected-summary">
                <span><i className="chart-summary-dot chart-summary-dot--income" aria-hidden="true" /><b>Income</b><strong>{money.format(income)}</strong></span>
                <span><i className="chart-summary-dot chart-summary-dot--expense" aria-hidden="true" /><b>Expenses</b><strong>{money.format(expenses)}</strong></span>
              </div>
            </div>
            <MonthPicker
              monthLabel={monthName.format(periodDate)}
              onMonthChange={changeMonth}
              nextDisabled={nextDisabled}
            />
          </section>
          <section className="dashboard-section">
            <div className="dashboard-section-title">
              <h3>Transactions</h3>
            </div>
            <div className="transaction-filters" role="search" aria-label="Filter and sort transactions">
              <label>
                <span>Category</span>
                <select value={filters.categoryId} onChange={event => updateFilter('categoryId', event.target.value)}>
                  <option value="">All</option>
                  {categories.map(category => <option key={category.id} value={category.id}>{category.name}</option>)}
                </select>
              </label>
              <label>
                <span>Account</span>
                <select value={filters.accountId} onChange={event => updateFilter('accountId', event.target.value)}>
                  <option value="">All</option>
                  {accounts.map(account => <option key={account.id} value={account.id}>{account.name}</option>)}
                </select>
              </label>
              <label>
                <span>Type</span>
                <select value={filters.type} onChange={event => updateFilter('type', event.target.value)}>
                  <option value="">All</option>
                  <option value="Expense">Expense</option>
                  <option value="Income">Income</option>
                </select>
              </label>
              <label>
                <span>Min €</span>
                <input inputMode="decimal" placeholder="0,00" value={filters.minAmount} onChange={event => updateFilter('minAmount', event.target.value)} />
              </label>
              <label>
                <span>Max €</span>
                <input inputMode="decimal" placeholder="Any" value={filters.maxAmount} onChange={event => updateFilter('maxAmount', event.target.value)} />
              </label>
              <label>
                <span>Sort by</span>
                <select value={sort} onChange={event => { setSort(event.target.value as SortKey); setPage(1) }}>
                  {Object.entries(sortOptions).map(([key, option]) => <option key={key} value={key}>{option.label}</option>)}
                </select>
              </label>
            </div>
            {hasFilters && (
              <div className="transaction-filters__summary">
                <span>{listLoading ? 'Filtering...' : listResult?.error ? 'Check the filters' : `${totalCount} matching ${totalCount === 1 ? 'transaction' : 'transactions'}`}</span>
                <button type="button" onClick={() => { setFilters(emptyFilters); setPage(1) }}>Clear filters</button>
              </div>
            )}
            <div className="transaction-list" aria-busy={listLoading}>
              {!listLoading && listResult?.error ? <p className="error" role="alert">{listResult.error}</p>
              : listLoading && !listResult?.data ? <p className="dashboard-empty" role="status">Loading transactions...</p>
              : transactions.length ? transactionsByDay.map(({ day, items: dayTransactions }, index) => {
                const dayTotal = dayTransactions.reduce((total, transaction) => (
                  transaction.type === 'Income' ? total + transaction.amount : total - transaction.amount
                ), 0)
                return (
                  <div className="transaction-day" key={`${day}-${index}`}>
                    <div className="transaction-day-header">
                      <strong>{date.format(new Date(`${day}T12:00:00`))}</strong>
                      <strong className={dayTotal >= 0 ? 'income' : 'expense'}>{dayTotal >= 0 ? '+' : ''}{money.format(dayTotal)}</strong>
                    </div>
                    <div className="transaction-day-card">
                      {dayTransactions.map(transaction => (
                        <div
                          className="transaction-row"
                          key={transaction.id}
                          role="button"
                          tabIndex={0}
                          onClick={() => openEditTransaction(transaction)}
                          onKeyDown={event => {
                            if (event.key === 'Enter' || event.key === ' ') {
                              event.preventDefault()
                              openEditTransaction(transaction)
                            }
                          }}
                        >
                          <span className="transaction-icon"><CategoryIcon name={transactionIconFor(transaction, categories)} /></span>
                          <div>
                            <strong>{transaction.categoryName}</strong>
                            <small>{transaction.description || 'No description'} · {transaction.accountName}</small>
                          </div>
                          <strong className={transaction.type === 'Income' ? 'income' : 'expense'}>{transaction.type === 'Income' ? '+' : '-'}{money.format(transaction.amount)}</strong>
                        </div>
                      ))}
                    </div>
                  </div>
                )
              }) : <p className="dashboard-empty">{hasFilters ? 'No transactions match these filters.' : 'No transactions yet.'}</p>}
            </div>
            {totalPages > 1 && (
              <div className="period-picker transaction-pagination">
                <button type="button" onClick={() => setPage(current => current - 1)} aria-label="Previous page" disabled={page <= 1 || listLoading}>‹</button>
                <strong>Page {page} of {totalPages} · {totalCount} transactions</strong>
                <button type="button" onClick={() => setPage(current => current + 1)} aria-label="Next page" disabled={page >= totalPages || listLoading}>›</button>
              </div>
            )}
          </section>
        </>
      )}
      {/* Botao flutuante: fica sempre visivel no fundo do ecra, alinhado com a coluna do Home. */}
      <div className="add-transaction-dock">
        <button
          type="button"
          className="add-transaction-button"
          onClick={openCreateTransaction}
          disabled={busy || !accounts.length || !categories.length}
          aria-label="Add transaction"
          title="Add transaction"
        >
          <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 5v14M5 12h14" /></svg>
        </button>
      </div>
      {transactionFormOpen && !addingCategory && (
        <div className="account-modal" role="presentation">
          <div className="account-modal__dialog transaction-modal" role="dialog" aria-modal="true" aria-labelledby="transaction-form-title">
            <div className="account-modal__header">
              <div>
                <h3 id="transaction-form-title">{editingTransaction ? 'Edit transaction' : 'New transaction'}</h3>
                <p>{editingTransaction ? 'Update the details of this transaction.' : 'Add the details of your new transaction.'}</p>
              </div>
              <button type="button" className="account-modal__close" aria-label="Close form" onClick={closeTransactionForm} disabled={transactionSaving}>×</button>
            </div>
            <form className="account-form transaction-form" onSubmit={saveTransaction}>
              <div className="account-form__fields">
                <div className="field">
                  <label htmlFor="transaction-type">Type</label>
                  <select id="transaction-type" value={transactionForm.type} onChange={event => {
                    const type = event.target.value as Transaction['type']
                    // Escolhe logo uma categoria do novo tipo (ou deixa "Select a category" se nao houver).
                    setTransactionForm(form => ({ ...form, type, categoryId: categoryFor(type, form.categoryId) }))
                  }}>
                    <option value="Expense">Expense</option>
                    <option value="Income">Income</option>
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="transaction-amount">Amount</label>
                  <input id="transaction-amount" inputMode="decimal" value={transactionForm.amount} onChange={event => setTransactionForm(form => ({ ...form, amount: event.target.value }))} required />
                </div>
                <div className="field">
                  <label htmlFor="transaction-date">Date</label>
                  <div className="transaction-date-control">
                    <input
                      id="transaction-date"
                      type="text"
                      inputMode="numeric"
                      placeholder="DD/MM/YYYY"
                      maxLength={10}
                      pattern="[0-9]{2}/[0-9]{2}/[0-9]{4}"
                      value={dateText}
                      onChange={event => {
                        const value = event.target.value
                        setDateText(value)
                        setTransactionForm(form => ({ ...form, date: parseDateEntry(value) }))
                      }}
                      required
                    />
                    <button
                      type="button"
                      className="transaction-date-control__calendar"
                      aria-label="Open calendar"
                      title="Open calendar"
                      onClick={openTransactionDatePicker}
                      disabled={transactionSaving}
                    >
                      <svg viewBox="0 0 24 24" aria-hidden="true">
                        <rect x="3" y="5" width="18" height="16" rx="2" />
                        <path d="M16 3v4M8 3v4M3 10h18" />
                      </svg>
                    </button>
                    <input
                      ref={transactionDatePicker}
                      className="transaction-date-control__native"
                      type="date"
                      value={transactionForm.date}
                      onChange={event => {
                        const value = event.target.value
                        setTransactionForm(form => ({ ...form, date: value }))
                        setDateText(formatDateForEntry(value))
                      }}
                      aria-hidden="true"
                      tabIndex={-1}
                    />
                  </div>
                </div>
                <div className="field">
                  <label htmlFor="transaction-account">Account</label>
                  <select id="transaction-account" value={transactionForm.accountId} onChange={event => setTransactionForm(form => ({ ...form, accountId: event.target.value }))}>
                    {accountGroups.map(group => (
                      <optgroup key={group.type} label={group.label}>
                        {group.accounts.map(account => <option key={account.id} value={account.id}>{account.name}</option>)}
                      </optgroup>
                    ))}
                  </select>
                </div>
                <div className="field">
                  <label htmlFor="transaction-description">Description</label>
                  <input id="transaction-description" value={transactionForm.description} onChange={event => setTransactionForm(form => ({ ...form, description: event.target.value }))} />
                </div>
              </div>
              <fieldset className="field category-selection" disabled={transactionSaving}>
                <legend>Category</legend>
                <div className="category-picker">
                  {categories.filter(category => category.type === transactionForm.type).map((category, index) => (
                    <div className="category-option-group" key={category.id}>
                      <label className="category-option">
                        <input
                          type="radio"
                          name="transaction-category"
                          value={category.id}
                          checked={transactionForm.categoryId === category.id}
                          required={index === 0}
                          onChange={() => setTransactionForm(form => ({ ...form, categoryId: category.id }))}
                        />
                        <span className="category-option__icon"><CategoryIcon name={categoryIconFor(category)} /></span>
                        <span className="category-option__name">{category.name}</span>
                      </label>
                      <button
                        type="button"
                        className="category-option-delete"
                        aria-label={`Delete ${category.name}`}
                        title={`Delete ${category.name}`}
                        onClick={() => {
                          setCategoryDeleteError('')
                          setCategoryToDelete(category)
                        }}
                      >
                        <CategoryDeleteIcon />
                      </button>
                    </div>
                  ))}
                  <button type="button" className="category-option category-option--add" onClick={openAddCategory}>
                    <span className="category-option__icon" aria-hidden="true">
                      <svg viewBox="0 0 24 24">
                        <path d="M12 5v14M5 12h14" />
                      </svg>
                    </span>
                    <span className="category-option__name">Add category</span>
                  </button>
                </div>
              </fieldset>
              {transactionError && <p className="error" role="alert">{transactionError}</p>}
              <div className="account-modal__footer">
                {editingTransaction && (
                  <button
                    type="button"
                    className="transaction-delete-button"
                    onClick={() => setConfirmingDelete(true)}
                    disabled={transactionSaving}
                    aria-label="Delete transaction"
                    title="Delete transaction"
                  >
                    <ActionIcon />
                    <span>Delete transaction</span>
                  </button>
                )}
                <button type="button" className="account-modal__cancel" onClick={closeTransactionForm} disabled={transactionSaving}>Cancel</button>
                <button className="submit account-form__submit" type="submit" disabled={transactionSaving}>
                  {transactionSaving ? 'Saving...' : editingTransaction ? 'Save transaction' : 'Add transaction'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}
      {confirmingDelete && editingTransaction && (
        <ConfirmDialog
          title="Delete transaction?"
          message="This transaction will be permanently deleted. This action cannot be undone."
          confirmLabel="Delete transaction"
          busy={transactionSaving}
          onConfirm={() => void deleteTransaction(editingTransaction)}
          onCancel={() => setConfirmingDelete(false)}
        />
      )}
      {categoryToDelete && (
        <ConfirmDialog
          title="Delete category?"
          message={`"${categoryToDelete.name}" will be deleted. Categories with transactions or budgets cannot be deleted.`}
          confirmLabel="Delete category"
          busy={categoryDeleting}
          error={categoryDeleteError}
          onConfirm={() => void deleteCategory()}
          onCancel={() => {
            setCategoryToDelete(null)
            setCategoryDeleteError('')
          }}
        />
      )}
      {transactionFormOpen && addingCategory && (
        <div className="account-modal" role="presentation">
          <div className="account-modal__dialog" role="dialog" aria-modal="true" aria-labelledby="category-form-title">
            <div className="account-modal__header">
              <div>
                <h3 id="category-form-title">Add category</h3>
                <p>Create a personal income or expense category.</p>
              </div>
              <button type="button" className="account-modal__close" aria-label="Close category form" disabled={categorySaving} onClick={() => setAddingCategory(false)}>×</button>
            </div>
            <form className="account-form" onSubmit={saveCategory}>
              <div className="account-form__fields category-form-fields">
                <div className="field">
                  <label htmlFor="category-name">Name</label>
                  <input id="category-name" autoFocus required maxLength={100} placeholder="e.g. Pets" value={categoryName} disabled={categorySaving} onChange={event => setCategoryName(event.target.value)} />
                </div>
                <fieldset className="category-icon-selection" disabled={categorySaving}>
                  <legend>Icon</legend>
                  <div className="category-icon-picker">
                    {categoryIconOptions.map((icon, index) => (
                      <label className="category-icon-option" key={icon}>
                        <input
                          type="radio"
                          name="category-icon"
                          value={icon}
                          checked={selectedCategoryIcon === icon}
                          required={index === 0}
                          onChange={() => setSelectedCategoryIcon(icon)}
                        />
                        <span><CategoryIcon name={icon} /></span>
                      </label>
                    ))}
                  </div>
                </fieldset>
                <div className="field">
                  <label htmlFor="category-type">Type</label>
                  <select id="category-type" required value={categoryType} disabled={categorySaving} onChange={event => setCategoryType(event.target.value as Category['type'])}>
                    <option value="Expense">Expense</option>
                    <option value="Income">Income</option>
                  </select>
                </div>
              </div>
              {categoryType !== transactionForm.type && <p className="category-form-note">This category will be available for {categoryType.toLowerCase()} transactions. Your current transaction will remain unchanged.</p>}
              {categoryError && <p className="error" role="alert">{categoryError}</p>}
              <div className="account-modal__footer">
                <button type="button" className="account-modal__cancel" disabled={categorySaving} onClick={() => setAddingCategory(false)}>Cancel</button>
                <button className="submit account-form__submit" type="submit" disabled={categorySaving}>{categorySaving ? 'Saving...' : 'Create category'}</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  )
}

function CategoryDeleteIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d="M4 7h16M9 7V4h6v3m-9 0 1 13h10l1-13M10 11v5m4-5v5" />
    </svg>
  )
}

// Cartao da proxima meta por concluir (a de prazo mais proximo).
function HomeGoalCard({ goals, onOpenGoals }: { goals: Goal[]; onOpenGoals: () => void }) {
  const goal = nextGoal(goals)
  if (!goal) {
    return (
      <section className="home-goal" aria-label="Savings goals">
        <div className="home-goal__top">
          <div>
            <span className="home-goal__label">Savings goals</span>
            <strong className="home-goal__name">
              {goals.length ? 'All your goals are completed.' : 'Set a goal and track your progress.'}
            </strong>
          </div>
          <button type="button" className="home-goal__link" onClick={onOpenGoals}>{goals.length ? 'View goals' : 'Add a goal'}</button>
        </div>
      </section>
    )
  }
  const progress = goalProgress(goal)
  return (
    <section className="home-goal" aria-label="Next goal">
      <div className="home-goal__top">
        <div>
          <span className="home-goal__label">Next goal</span>
          <strong className="home-goal__name">{goal.name}</strong>
        </div>
        <button type="button" className="home-goal__link" onClick={onOpenGoals}>View goals</button>
      </div>
      <GoalProgressBar percent={progress.percent} tone={progress.tone} label={`${goal.name} progress`} />
      <div className="goal-card__amounts">
        <span><b>{money.format(goal.currentAmount)}</b> of {money.format(goal.targetAmount)} · {Math.floor(progress.percent)}%</span>
        <span className="home-goal__detail">{progress.detail}</span>
      </div>
    </section>
  )
}

function periodRange({ year, month }: { year: number; month: number }) {
  const prefix = `${year}-${String(month).padStart(2, '0')}`
  return { start: `${prefix}-01`, end: `${prefix}-${new Date(year, month, 0).getDate()}` }
}

function ActionIcon() {
  return (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d="M5 7h14M10 4h4l1 3H9l1-3ZM8 10v7m4-7v7m4-7v7M6 7l1 13h10l1-13" />
    </svg>
  )
}
