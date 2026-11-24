import { useCallback, useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { apiMutation, apiRequest } from '../../api/client'
import { authRequest } from '../auth/auth'
import type { User } from '../auth/auth'
import type { AuthPageMode } from '../auth/AuthPage'
import MainNavigation from './MainNavigation'
import ConfirmDialog from './ConfirmDialog'
import GoalProgressBar from './GoalProgressBar'
import { goalMoney as money, goalProgress, parseAmount } from './goals'
import type { Goal } from './goals'
import '../../styles/accounts.css'
import '../../styles/dashboard.css'
import '../../styles/goals.css'

type Account = { id: string; name: string; balance: number }
type GoalForm = { name: string; targetAmount: string; currentAmount: string; deadline: string; accountId: string }
const emptyForm: GoalForm = { name: '', targetAmount: '', currentAmount: '', deadline: '', accountId: '' }

function toInput(value: number) {
  return value.toFixed(2).replace('.', ',')
}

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
      targetAmount: toInput(goal.targetAmount),
      currentAmount: toInput(goal.currentAmount),
      deadline: goal.deadline ?? '',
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
    if (!form.name.trim()) return setFormError('Enter a name for the goal.')
    if (targetAmount === null || targetAmount <= 0) return setFormError('Enter a target amount greater than zero, with at most two decimal places.')
    if (currentAmount === null) return setFormError('Enter a valid saved amount, with at most two decimal places.')

    setSaving(true)
    setFormError('')
    try {
      const body = {
        name: form.name.trim(),
        targetAmount,
        currentAmount,
        deadline: form.deadline || null,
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

  async function addContribution(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!contributionGoal) return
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
      await loadGoals()
    } catch (requestError) {
      setGoalToDelete(null)
      setError(requestError instanceof Error ? requestError.message : 'Unable to delete the goal.')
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

          <section className="dashboard-section">
            <div className="dashboard-section-title">
              <h3>My goals <span className="section-count">{goals.length}</span></h3>
              <button type="button" onClick={openCreateForm}>+ Add goal</button>
            </div>
            {goals.length > 0 ? (
              <div className="goals-list">
                {goals.map(goal => {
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
                    </article>
                  )
                })}
              </div>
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
                  <input id="goal-deadline" type="date" value={form.deadline} min={editingGoal ? undefined : todayInput()} onChange={event => setForm(current => ({ ...current, deadline: event.target.value }))} />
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
    </div>
  )
}

function ActionIcon({ action }: { action: 'edit' | 'delete' }) {
  return action === 'edit' ? (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d="m4 16.5-.8 3.8 3.8-.8L18.6 7.9a2 2 0 0 0-2.8-2.8L4 16.5Z" />
      <path d="m14.4 6.4 3.2 3.2" />
    </svg>
  ) : (
    <svg viewBox="0 0 24 24" aria-hidden="true">
      <path d="M5 7h14M10 4h4l1 3H9l1-3ZM8 10v7m4-7v7m4-7v7M6 7l1 13h10l1-13" />
    </svg>
  )
}
