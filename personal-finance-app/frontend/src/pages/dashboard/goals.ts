// Tipos e calculos das metas, usados na pagina Goals e no cartao do Home.
export type Goal = {
  id: string
  name: string
  targetAmount: number
  currentAmount: number
  deadline: string | null // 'YYYY-MM-DD'
  accountId: string | null // conta onde o dinheiro da meta esta guardado
  accountName: string | null
}

export type GoalTone = 'completed' | 'overdue' | 'progress'

export const goalMoney = new Intl.NumberFormat('pt-PT', { style: 'currency', currency: 'EUR' })
const deadlineFormat = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' })
const DAY = 24 * 60 * 60 * 1000
const AVERAGE_DAYS_PER_MONTH = 30.44

function parseDate(value: string) {
  const [year, month, day] = value.split('-').map(Number)
  return new Date(year, month - 1, day)
}

export function formatDeadline(value: string) {
  return deadlineFormat.format(parseDate(value))
}

export function goalProgress(goal: Goal, today = new Date()) {
  const percent = goal.targetAmount > 0 ? (goal.currentAmount / goal.targetAmount) * 100 : 0
  const remaining = Math.max(goal.targetAmount - goal.currentAmount, 0)
  const completed = remaining === 0
  const startOfToday = new Date(today.getFullYear(), today.getMonth(), today.getDate())
  const daysLeft = goal.deadline ? Math.round((parseDate(goal.deadline).getTime() - startOfToday.getTime()) / DAY) : null
  const overdue = !completed && daysLeft !== null && daysLeft < 0
  // Pelo menos 1 mes, para nao dividir por zero quando o prazo e este mes.
  const monthsLeft = daysLeft !== null && daysLeft >= 0 ? Math.max(1, Math.ceil(daysLeft / AVERAGE_DAYS_PER_MONTH)) : null
  const monthlyNeeded = !completed && monthsLeft ? remaining / monthsLeft : null

  const tone: GoalTone = completed ? 'completed' : overdue ? 'overdue' : 'progress'
  const status = completed ? 'Completed' : overdue ? 'Overdue' : 'In progress'
  const detail = completed
    ? goal.currentAmount > goal.targetAmount
      ? `Goal reached, ${goalMoney.format(goal.currentAmount - goal.targetAmount)} over the target`
      : 'Goal reached'
    : overdue
      ? `Deadline was ${formatDeadline(goal.deadline!)} · ${goalMoney.format(remaining)} left`
      : monthlyNeeded !== null
        ? `${goalMoney.format(monthlyNeeded)}/month to reach it by ${formatDeadline(goal.deadline!)}`
        : `${goalMoney.format(remaining)} left · No deadline`

  return { percent, remaining, completed, overdue, monthlyNeeded, tone, status, detail }
}

// Proxima meta a mostrar no Home: a primeira por concluir (a API ja ordena pelo prazo mais proximo).
export function nextGoal(goals: Goal[]) {
  return goals.find(goal => goal.currentAmount < goal.targetAmount) ?? null
}

// Aceita "12,50" ou "12.50". Devolve null se nao for um valor com ate 2 casas decimais.
export function parseAmount(value: string) {
  const normalized = value.trim().replace(/\s/g, '').replace(',', '.')
  if (!/^\d+(\.\d{1,2})?$/.test(normalized)) return null
  return Number(normalized)
}
