import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent } from 'react'
import { apiMutation, apiRequest } from '../../api/client'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import ActionIcon from './ActionIcon'
import CalendarDateInput from './CalendarDateInput'
import MainNavigation from './MainNavigation'
import ConfirmDialog from './ConfirmDialog'
import GoalProgressBar from './GoalProgressBar'
import { formatDateForEntry, parseDateEntry } from './dateInputs'
import { formatDecimalInput } from './formatters'
import { formatDeadline, goalMoney as money, goalProgress, parseAmount } from './goals'
import type { Goal } from './goals'
import { logoutAndExit } from './logout'
import '../../styles/accounts.css'
import '../../styles/dashboard.css'
import '../../styles/goals.css'

type Account = { id: string; name: string; balance: number }
type GoalForm = { name: string; targetAmount: string; currentAmount: string; deadline: string; accountId: string }
type GoalContribution = { id: string; amount: number; date: string; fromAccountName: string | null }
const emptyForm: GoalForm = { name: '', targetAmount: '', currentAmount: '', deadline: '', accountId: '' }
const contributionDate = new Intl.DateTimeFormat('en-GB', { day: '2-digit', month: 'short', year: 'numeric' })

function todayInput() {
  const today = new Date()
  return `${today.getFullYear()}-${String(today.getMonth() + 1).padStart(2, '0')}-${String(today.getDate()).padStart(2, '0')}`
}

export default function GoalsPage({
  user,
  onNavigate,
  onLogout,
}: {
  user: User
  onNavigate: (page: AuthPageMode) => void
  onLogout: () => void
}) {
  const [goals, setGoals] = useState<Goal[]>([])
  const [accounts, setAccounts] = useState<Account[]>([])
  const [fromAccountId, setFromAccountId] = useState('')
  const [busy, setBusy] = useState(true)
  const [error, setError] = useState('')
  const [saving, setSaving] = useState(false)
  const [formOpen, setFormOpen] = useState(false)
  const [editingGoal, setEditingGoal] = useState<Goal | null>(null)
  const [form, setForm] = useState<GoalForm>(emptyForm)
  const [formError, setFormError] = useState('')
  const [contributionGoal, setContributionGoal] = useState<Goal | null>(null)
  const [contribution, setContribution] = useState('')
  const [goalToDelete, setGoalToDelete] = useState<Goal | null>(null)
  const [goalFilter, setGoalFilter] = useState<'all' | 'active' | 'completed'>('all')
  const [goalSort, setGoalSort] = useState<'deadline' | 'progress' | 'remaining'>('deadline')
  const [expandedHistoryGoalId, setExpandedHistoryGoalId] = useState<string | null>(null)
  const [goalContributions, setGoalContributions] = useState<GoalContribution[]>([])
  const [historyLoading, setHistoryLoading] = useState(false)
  const [historyError, setHistoryError] = useState('')
  const [editingContribution, setEditingContribution] = useState<{ goalId: string; item: GoalContribution } | null>(null)
  const [contributionEditAmount, setContributionEditAmount] = useState('')
  const [contributionEditDate, setContributionEditDate] = useState('')
  const [contributionEditError, setContributionEditError] = useState('')
  const [contributionToDelete, setContributionToDelete] = useState<{ goalId: string; item: GoalContribution } | null>(null)
  const [contributionDeleteError, setContributionDeleteError] = useState('')
  const historyRequestId = useRef(0)

  // As contas sao recarregadas com as metas, porque uma transferencia muda os saldos.
  const loadGoals = useCallback(() => Promise.all([apiRequest<Goal[]>('goals'), apiRequest<Account[]>('accounts')])
    .then(([loadedGoals, loadedAccounts]) => {
      setGoals(loadedGoals)
      setAccounts(loadedAccounts)
    })
    .catch(requestError => setError(requestError instanceof Error ? requestError.message : 'Unable to load your goals.'))
    .finally(() => setBusy(false)), [])

  useEffect(() => {
    void loadGoals()
  }, [loadGoals])

  const totalSaved = goals.reduce((total, goal) => total + goal.currentAmount, 0)
  const totalTarget = goals.reduce((total, goal) => total + goal.targetAmount, 0)
  const totalPercent = totalTarget > 0 ? Math.min((totalSaved / totalTarget) * 100, 100) : 0
  const completedCount = goals.filter(goal => goal.currentAmount >= goal.targetAmount).length
  const activeGoals = goals.filter(goal => goal.currentAmount < goal.targetAmount)
  const totalRemaining = activeGoals.reduce((total, goal) => total + Math.max(goal.targetAmount - goal.currentAmount, 0), 0)
  const overdueGoals = activeGoals.filter(goal => goal.deadline && goal.deadline < todayInput())
  const nextDeadlineGoal = activeGoals
    .filter(goal => goal.deadline && goal.deadline >= todayInput())
    .sort((first, second) => first.deadline!.localeCompare(second.deadline!))[0]
  const visibleGoals = goals
    .filter(goal => goalFilter === 'all'
      || (goalFilter === 'active' ? goal.currentAmount < goal.targetAmount : goal.currentAmount >= goal.targetAmount))
    .sort((first, second) => {
      if (goalSort === 'progress') return goalProgress(second).percent - goalProgress(first).percent
      if (goalSort === 'remaining') {
        return Math.max(first.targetAmount - first.currentAmount, 0)
          - Math.max(second.targetAmount - second.currentAmount, 0)
      }
      return (first.deadline ?? '9999-12-31').localeCompare(second.deadline ?? '9999-12-31')
        || first.name.localeCompare(second.name)
    })

  function openCreateForm() {
    setEditingGoal(null)
    setForm(emptyForm)
    setFormError('')
    setFormOpen(true)
  }

  function openEditForm(goal: Goal) {
    setEditingGoal(goal)
    setForm({
      name: goal.name,
      targetAmount: formatDecimalInput(goal.targetAmount),
      currentAmount: formatDecimalInput(goal.currentAmount),
      deadline: formatDateForEntry(goal.deadline ?? ''),
      accountId: goal.accountId ?? '',
    })
    setFormError('')
    setFormOpen(true)
  }

  function closeForm() {
    setFormOpen(false)
    setEditingGoal(null)
  }

  async function saveGoal(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const targetAmount = parseAmount(form.targetAmount)
    const currentAmount = form.currentAmount.trim() ? parseAmount(form.currentAmount) : 0
    const deadline = parseDateEntry(form.deadline)
    if (!form.name.trim()) return setFormError('Enter a name for the goal.')
    if (targetAmount === null || targetAmount <= 0) return setFormError('Enter a target amount greater than zero, with at most two decimal places.')
    if (currentAmount === null) return setFormError('Enter a valid saved amount, with at most two decimal places.')
    if (form.deadline && !deadline) return setFormError('Enter a valid deadline as DD/MM/YYYY.')
    if (!editingGoal && deadline && deadline < todayInput()) return setFormError('Deadline cannot be in the past.')

    setSaving(true)
    setFormError('')
    try {
      const body = {
        name: form.name.trim(),
        targetAmount,
        currentAmount,
        deadline: deadline || null,
        accountId: form.accountId || null,
      }
      if (editingGoal) await apiMutation<Goal>(`goals/${editingGoal.id}`, 'PUT', body)
      else await apiMutation<Goal>('goals', 'POST', body)
      closeForm()
      await loadGoals()
    } catch (requestError) {
      setFormError(requestError instanceof Error ? requestError.message : 'Unable to save the goal.')
    } finally {
      setSaving(false)
    }
  }

  function openContribution(goal: Goal) {
    setContributionGoal(goal)
    setContribution('')
    setFormError('')
    // Por omissao, o dinheiro vem de outra conta (para ser transferido para a conta da meta).
    setFromAccountId(goal.accountId
      ? accounts.find(account => account.id !== goal.accountId)?.id ?? goal.accountId
      : '')
  }

  async function loadContributionHistory(goalId: string) {
    const requestId = ++historyRequestId.current
    setHistoryLoading(true)
    setHistoryError('')
    try {
      const history = await apiRequest<GoalContribution[]>(`goals/${goalId}/contributions`)
      if (requestId === historyRequestId.current) setGoalContributions(history)
    } catch (requestError) {
      if (requestId === historyRequestId.current) {
        setHistoryError(requestError instanceof Error ? requestError.message : 'Unable to load contribution history.')
      }
    } finally {
      if (requestId === historyRequestId.current) setHistoryLoading(false)
    }
  }

  function toggleContributionHistory(goalId: string) {
    if (expandedHistoryGoalId === goalId) {
      historyRequestId.current += 1
      setExpandedHistoryGoalId(null)
      setHistoryLoading(false)
      setHistoryError('')
      return
    }
    setExpandedHistoryGoalId(goalId)
    setGoalContributions([])
    void loadContributionHistory(goalId)
  }

  function openContributionEditor(goalId: string, item: GoalContribution) {
    setEditingContribution({ goalId, item })
    setContributionEditAmount(formatDecimalInput(item.amount))
    setContributionEditDate(formatDateForEntry(item.date.slice(0, 10)))
    setContributionEditError('')
  }

  async function saveContributionEdit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!editingContribution) return
    const amount = parseAmount(contributionEditAmount)
    if (amount === null || amount <= 0) {
      setContributionEditError('Enter an amount greater than zero, with at most two decimal places.')
      return
    }
    const date = parseDateEntry(contributionEditDate)
    if (!date) {
      setContributionEditError('Enter a valid contribution date as DD/MM/YYYY.')
      return
    }

    setSaving(true)
    setContributionEditError('')
    try {
      await apiMutation<GoalContribution>(
        `goals/${editingContribution.goalId}/contributions/${editingContribution.item.id}`,
        'PUT',
        { amount, date },
      )
      const goalId = editingContribution.goalId
      setEditingContribution(null)
      await loadGoals()
      if (expandedHistoryGoalId === goalId) await loadContributionHistory(goalId)
    } catch (requestError) {
      setContributionEditError(requestError instanceof Error ? requestError.message : 'Unable to update the contribution.')
    } finally {
      setSaving(false)
    }
  }

  async function deleteContribution() {
    if (!contributionToDelete) return
    setSaving(true)
    setContributionDeleteError('')
    try {
      await apiMutation<void>(
        `goals/${contributionToDelete.goalId}/contributions/${contributionToDelete.item.id}`,
        'DELETE',
      )
      const goalId = contributionToDelete.goalId
      setContributionToDelete(null)
      await loadGoals()
      if (expandedHistoryGoalId === goalId) await loadContributionHistory(goalId)
    } catch (requestError) {
      setContributionDeleteError(requestError instanceof Error ? requestError.message : 'Unable to delete the contribution.')
    } finally {
      setSaving(false)
    }
  }

  async function addContribution(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!contributionGoal) return
    const goalId = contributionGoal.id
    const amount = parseAmount(contribution)
    if (amount === null || amount <= 0) return setFormError('Enter an amount greater than zero, with at most two decimal places.')

    setSaving(true)
    setFormError('')
    try {
      await apiMutation<Goal>(`goals/${contributionGoal.id}/contributions`, 'POST', {
        amount,
        fromAccountId: contributionGoal.accountId ? fromAccountId || null : null,
      })
      setContributionGoal(null)
      await loadGoals()
      if (expandedHistoryGoalId === goalId) await loadContributionHistory(goalId)
    } catch (requestError) {
      setFormError(requestError instanceof Error ? requestError.message : 'Unable to add money to the goal.')
    } finally {
      setSaving(false)
    }
  }

  async function deleteGoal(goal: Goal) {
    setSaving(true)
    try {
      await apiMutation<void>(`goals/${goal.id}`, 'DELETE')
      setGoalToDelete(null)
      if (expandedHistoryGoalId === goal.id) setExpandedHistoryGoalId(null)
      await loadGoals()
    } catch (requestError) {
      setGoalToDelete(null)
      setError(requestError instanceof Error ? requestError.message : 'Unable to delete the goal.')
    } finally {
      setSaving(false)
    }
  }

  const logout = () => logoutAndExit(onLogout)

  const contributionRemaining = contributionGoal ? goalProgress(contributionGoal).remaining : 0
  // Explica o que vai acontecer ao dinheiro antes de confirmar.
  const contributionAmount = parseAmount(contribution)
  const fromAccount = accounts.find(account => account.id === fromAccountId)
  const amountText = contributionAmount ? money.format(contributionAmount) : 'The money'
  const contributionHint = !contributionGoal
    ? ''
    : !contributionGoal.accountId
      ? 'This goal is not linked to an account, so no money is moved. Link it to an account to transfer money into it.'
      : fromAccountId === contributionGoal.accountId
        ? `${amountText} is already in ${contributionGoal.accountName}, so it is only set aside for this goal.`
        : `${amountText} will move from ${fromAccount?.name ?? 'the selected account'} to ${contributionGoal.accountName}.${
          fromAccount && contributionAmount && contributionAmount > fromAccount.balance ? ` ${fromAccount.name} will have a negative balance.` : ''}`

  return (
    <div className="dashboard goals-page">
      <header className="dashboard-header">
        <div>
          <span className="eyebrow">PERSONAL FINANCE</span>
          <h2 id="form-title">Your goals, {user.name}.</h2>
          <p className="subtitle">Save for what matters to you.</p>
        </div>
        <button className="dashboard-logout" onClick={logout}>Sign out</button>
      </header>
      <MainNavigation page="goals" onNavigate={onNavigate} />
      {busy && <p role="status">Loading your goals...</p>}
      {error && <p className="error" role="alert">{error}</p>}
      {!busy && !error && (
        <>
          <section className="accounts-hero goals-hero" aria-label="Total saved">
            <div>
              <span className="accounts-hero__label">Total saved</span>
              <strong>{money.format(totalSaved)}</strong>
              <small>
                {goals.length
                  ? `of ${money.format(totalTarget)} · ${completedCount} of ${goals.length} ${goals.length === 1 ? 'goal' : 'goals'} completed`
                  : 'Create a goal to start saving'}
              </small>
            </div>
            <span className="accounts-hero__mark goals-hero__mark" aria-hidden="true">{Math.round(totalPercent)}%</span>
          </section>
          <section className="goals-overview" aria-label="Active goal summary">
            <article>
              <span>Still to save</span>
              <strong>{money.format(totalRemaining)}</strong>
              <small>Across {activeGoals.length} active {activeGoals.length === 1 ? 'goal' : 'goals'}</small>
            </article>
            <article>
              <span>Next deadline</span>
              <strong>
                {nextDeadlineGoal
                  ? formatDeadline(nextDeadlineGoal.deadline!)
                  : overdueGoals.length
                    ? `${overdueGoals.length} overdue ${overdueGoals.length === 1 ? 'goal' : 'goals'}`
                    : 'No upcoming deadline'}
              </strong>
              <small>
                {nextDeadlineGoal?.name
                  ?? (overdueGoals.length ? 'Review your overdue goals' : 'Add a deadline to plan your savings')}
              </small>
            </article>
          </section>

          <section className="dashboard-section">
            <div className="dashboard-section-title">
              <h3>My goals <span className="section-count">{goals.length}</span></h3>
              <button type="button" onClick={openCreateForm}>+ Add goal</button>
            </div>
            <div className="goal-list-controls">
              <div className="goal-filter" role="group" aria-label="Filter goals">
                {([
                  ['all', 'All'],
                  ['active', 'Active'],
                  ['completed', 'Completed'],
                ] as const).map(([filter, label]) => (
                  <button
                    type="button"
                    key={filter}
                    className={goalFilter === filter ? 'goal-filter__button goal-filter__button--selected' : 'goal-filter__button'}
                    aria-pressed={goalFilter === filter}
                    onClick={() => setGoalFilter(filter)}
                  >
                    {label}
                  </button>
                ))}
              </div>
              <label className="goal-sort" htmlFor="goal-sort">
                <span>Sort by</span>
                <select id="goal-sort" value={goalSort} onChange={event => setGoalSort(event.target.value as typeof goalSort)}>
                  <option value="deadline">Deadline</option>
                  <option value="progress">Progress</option>
                  <option value="remaining">Amount remaining</option>
                </select>
              </label>
            </div>
            {goals.length > 0 ? (
              visibleGoals.length ? (
                <div className="goals-list">
                {visibleGoals.map(goal => {
                  const progress = goalProgress(goal)
                  return (
                    <article className="goal-card" key={goal.id}>
                      <div className="goal-card__top">
                        <span className={`goal-icon goal-icon--${progress.tone}`} aria-hidden="true">{progress.completed ? '✓' : '◎'}</span>
                        <div className="goal-card__details">
                          <strong>{goal.name}</strong>
                          <span>{progress.detail}</span>
                        </div>
                        <div className="account-card__actions">
                          <button
                            type="button"
                            className="goal-history-toggle"
                            aria-expanded={expandedHistoryGoalId === goal.id}
                            onClick={() => toggleContributionHistory(goal.id)}
                          >
                            {expandedHistoryGoalId === goal.id ? 'Hide history' : 'History'}
                          </button>
                          <button type="button" className="goal-add-money" onClick={() => openContribution(goal)} disabled={saving}>+ Add money</button>
                          <button type="button" className="account-action account-action--edit" aria-label={`Edit ${goal.name}`} title={`Edit ${goal.name}`} onClick={() => openEditForm(goal)}><ActionIcon action="edit" /></button>
                          <button type="button" className="account-action account-action--delete" aria-label={`Delete ${goal.name}`} title={`Delete ${goal.name}`} onClick={() => setGoalToDelete(goal)} disabled={saving}><ActionIcon action="delete" /></button>
                        </div>
                      </div>
                      <GoalProgressBar percent={progress.percent} tone={progress.tone} label={`${goal.name} progress`} />
                      <div className="goal-card__amounts">
                        <span>
                          <b>{money.format(goal.currentAmount)}</b> of {money.format(goal.targetAmount)}
                          {goal.accountName && <span className="goal-card__account"> · in {goal.accountName}</span>}
                        </span>
                        <span className={`goal-status goal-status--${progress.tone}`}>{Math.floor(progress.percent)}% · {progress.status}</span>
                      </div>
                      {expandedHistoryGoalId === goal.id && (
                        <section className="goal-history" aria-label={`${goal.name} contribution history`}>
                          <h4>Contribution history</h4>
                          {historyLoading ? (
                            <p role="status">Loading contribution history...</p>
                          ) : historyError ? (
                            <p className="error" role="alert">{historyError}</p>
                          ) : goalContributions.length ? (
                            <ul>
                              {goalContributions.map(item => (
                                <li key={item.id}>
                                  <div className="goal-history__details">
                                    <div>
                                      <strong>{money.format(item.amount)}</strong>
                                      <small>{contributionDate.format(new Date(item.date))}</small>
                                    </div>
                                    <span>{item.fromAccountName ? `From ${item.fromAccountName}` : 'No source account'}</span>
                                  </div>
                                  <div className="goal-history__actions">
                                    <button
                                      type="button"
                                      className="account-action account-action--edit"
                                      aria-label={`Edit ${money.format(item.amount)} contribution`}
                                      title="Edit contribution"
                                      onClick={() => openContributionEditor(goal.id, item)}
                                    >
                                      <ActionIcon action="edit" />
                                    </button>
                                    <button
                                      type="button"
                                      className="account-action account-action--delete"
                                      aria-label={`Delete ${money.format(item.amount)} contribution`}
                                      title="Delete contribution"
                                      onClick={() => {
                                        setContributionDeleteError('')
                                        setContributionToDelete({ goalId: goal.id, item })
                                      }}
                                    >
                                      <ActionIcon action="delete" />
                                    </button>
                                  </div>
                                </li>
                              ))}
                            </ul>
                          ) : <p>No contributions recorded yet.</p>}
                        </section>
                      )}
                    </article>
                  )
                })}
                </div>
              ) : <p className="dashboard-empty">No goals match this filter.</p>
            ) : <p className="dashboard-empty">You have no goals yet. Add one to start saving for it.</p>}
          </section>
        </>
      )}

      {formOpen && (
        <div className="account-modal" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget && !saving) closeForm() }}>
          <div className="account-modal__dialog" role="dialog" aria-modal="true" aria-labelledby="goal-form-title">
            <div className="account-modal__header">
              <div>
                <h3 id="goal-form-title">{editingGoal ? 'Edit goal' : 'New goal'}</h3>
                <p>{editingGoal ? 'Update the details of this goal.' : 'Choose what you are saving for and how much you need.'}</p>
              </div>
              <button type="button" className="account-modal__close" aria-label="Close form" onClick={closeForm} disabled={saving}>×</button>
            </div>
            <form className="account-form" onSubmit={saveGoal} noValidate>
              <div className="account-form__fields goal-form__fields">
                <div className="field goal-form__name">
                  <label htmlFor="goal-name">Goal name</label>
                  <input id="goal-name" value={form.name} maxLength={150} onChange={event => setForm(current => ({ ...current, name: event.target.value }))} placeholder="e.g. Holiday" required />
                </div>
                <div className="field">
                  <label htmlFor="goal-target">Target amount</label>
                  <input id="goal-target" inputMode="decimal" value={form.targetAmount} onChange={event => setForm(current => ({ ...current, targetAmount: event.target.value }))} placeholder="0,00" required />
                </div>
                <div className="field">
                  <label htmlFor="goal-current">Saved so far</label>
                  <input id="goal-current" inputMode="decimal" value={form.currentAmount} onChange={event => setForm(current => ({ ...current, currentAmount: event.target.value }))} placeholder="0,00" />
                </div>
                <div className="field">
                  <label htmlFor="goal-deadline">Deadline <span className="field-optional">(optional)</span></label>
                  <CalendarDateInput
                    id="goal-deadline"
                    value={form.deadline}
                    minDate={editingGoal ? undefined : todayInput()}
                    onChange={deadline => setForm(current => ({ ...current, deadline }))}
                  />
                </div>
                <div className="field goal-form__name">
                  <label htmlFor="goal-account">Saved in <span className="field-optional">(account where this money is kept)</span></label>
                  <select id="goal-account" value={form.accountId} onChange={event => setForm(current => ({ ...current, accountId: event.target.value }))}>
                    <option value="">Not linked to an account</option>
                    {accounts.map(account => <option key={account.id} value={account.id}>{account.name}</option>)}
                  </select>
                </div>
              </div>
              {formError && <p className="error" role="alert">{formError}</p>}
              <div className="account-modal__footer">
                <button type="button" className="account-modal__cancel" onClick={closeForm} disabled={saving}>Cancel</button>
                <button className="submit account-form__submit" type="submit" disabled={saving}>{saving ? 'Saving...' : editingGoal ? 'Save goal' : 'Add goal'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {editingContribution && (
        <div className="account-modal" role="presentation">
          <div className="account-modal__dialog goal-contribution-edit" role="dialog" aria-modal="true" aria-labelledby="contribution-edit-title">
            <div className="account-modal__header">
              <div>
                <h3 id="contribution-edit-title">Edit contribution</h3>
                <p>Correct the amount or date for {editingContribution.item.fromAccountName ?? 'this contribution'}.</p>
              </div>
              <button
                type="button"
                className="account-modal__close"
                aria-label="Close form"
                onClick={() => setEditingContribution(null)}
                disabled={saving}
              >
                ×
              </button>
            </div>
            <form className="account-form" onSubmit={saveContributionEdit} noValidate>
              <div className="account-form__fields goal-contribution-edit__fields">
                <div className="field">
                  <label htmlFor="contribution-edit-amount">Amount</label>
                  <input
                    id="contribution-edit-amount"
                    inputMode="decimal"
                    value={contributionEditAmount}
                    onChange={event => setContributionEditAmount(event.target.value)}
                    required
                  />
                </div>
                <div className="field">
                  <label htmlFor="contribution-edit-date">Date</label>
                  <CalendarDateInput
                    id="contribution-edit-date"
                    value={contributionEditDate}
                    onChange={setContributionEditDate}
                    required
                  />
                </div>
              </div>
              <p className="goal-contribution__hint">
                The source account is kept unchanged. To correct it, delete this contribution and add it again.
              </p>
              {contributionEditError && <p className="error" role="alert">{contributionEditError}</p>}
              <div className="account-modal__footer">
                <button type="button" className="account-modal__cancel" onClick={() => setEditingContribution(null)} disabled={saving}>Cancel</button>
                <button className="submit account-form__submit" type="submit" disabled={saving}>{saving ? 'Saving...' : 'Save changes'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {contributionGoal && (
        <div className="account-modal" role="presentation" onMouseDown={event => { if (event.target === event.currentTarget && !saving) setContributionGoal(null) }}>
          <div className="account-modal__dialog goal-contribution" role="dialog" aria-modal="true" aria-labelledby="contribution-title">
            <div className="account-modal__header">
              <div>
                <h3 id="contribution-title">Add money to {contributionGoal.name}</h3>
                <p>
                  {contributionRemaining > 0
                    ? `${money.format(contributionRemaining)} left to reach ${money.format(contributionGoal.targetAmount)}.`
                    : 'This goal is already reached. You can keep saving.'}
                </p>
              </div>
              <button type="button" className="account-modal__close" aria-label="Close form" onClick={() => setContributionGoal(null)} disabled={saving}>×</button>
            </div>
            <form className="account-form" onSubmit={addContribution} noValidate>
              <div className="field">
                <label htmlFor="contribution-amount">Amount</label>
                <input id="contribution-amount" inputMode="decimal" value={contribution} onChange={event => setContribution(event.target.value)} placeholder="0,00" autoFocus required />
              </div>
              {contributionGoal.accountId ? (
                <div className="field">
                  <label htmlFor="contribution-from">From account</label>
                  <select id="contribution-from" value={fromAccountId} onChange={event => setFromAccountId(event.target.value)}>
                    {accounts.map(account => (
                      <option key={account.id} value={account.id}>{account.name} · {money.format(account.balance)}</option>
                    ))}
                  </select>
                </div>
              ) : null}
              <p className="goal-contribution__hint">{contributionHint}</p>
              {formError && <p className="error" role="alert">{formError}</p>}
              <div className="account-modal__footer">
                <button type="button" className="account-modal__cancel" onClick={() => setContributionGoal(null)} disabled={saving}>Cancel</button>
                <button className="submit account-form__submit" type="submit" disabled={saving}>{saving ? 'Saving...' : 'Add money'}</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {goalToDelete && (
        <ConfirmDialog
          title="Delete goal?"
          message={`"${goalToDelete.name}" will be permanently deleted. This action cannot be undone.`}
          confirmLabel="Delete goal"
          busy={saving}
          onConfirm={() => void deleteGoal(goalToDelete)}
          onCancel={() => setGoalToDelete(null)}
        />
      )}
      {contributionToDelete && (
        <ConfirmDialog
          title="Delete contribution?"
          message={`This removes ${money.format(contributionToDelete.item.amount)} from the goal and reverses its account transfer, if any. This action cannot be undone.`}
          confirmLabel="Delete contribution"
          busy={saving}
          error={contributionDeleteError}
          onConfirm={() => void deleteContribution()}
          onCancel={() => {
            setContributionToDelete(null)
            setContributionDeleteError('')
          }}
        />
      )}
    </div>
  )
}
