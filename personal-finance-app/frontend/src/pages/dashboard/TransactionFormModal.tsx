import { useState } from 'react'
import type { FormEvent } from 'react'
import CalendarDateInput from './CalendarDateInput'
import { CategoryIcon } from './CategoryIcon'
import { getCategoryIconName } from './categoryIcons'
import { formatDateForEntry, parseDateEntry } from './dateInputs'
import '../../styles/accounts.css'
import '../../styles/dashboard.css'

export type TransactionFormValues = {
  accountId: string
  categoryId: string
  amount: string
  type: 'Income' | 'Expense'
  date: string
  description: string
}

type AccountOption = { id: string; name: string }
type CategoryOption = { id: string; name: string; type: TransactionFormValues['type']; icon?: string }
type TransactionFormField = Exclude<keyof TransactionFormValues, 'type'>

export default function TransactionFormModal({
  accounts,
  categories,
  form,
  isEditing,
  saving,
  error,
  onFieldChange,
  onTypeChange,
  onSubmit,
  onClose,
  onDelete,
  onAddCategory,
  onDeleteCategory,
}: {
  accounts: AccountOption[]
  categories: CategoryOption[]
  form: TransactionFormValues
  isEditing: boolean
  saving: boolean
  error: string
  onFieldChange: (field: TransactionFormField, value: string) => void
  onTypeChange: (type: TransactionFormValues['type']) => void
  onSubmit: (event: FormEvent<HTMLFormElement>) => void
  onClose: () => void
  onDelete?: () => void
  onAddCategory?: () => void
  onDeleteCategory?: (category: CategoryOption) => void
}) {
  const [dateText, setDateText] = useState(() => formatDateForEntry(form.date))

  return (
    <div className="account-modal" role="presentation">
      <div className="account-modal__dialog transaction-modal" role="dialog" aria-modal="true" aria-labelledby="transaction-form-title">
        <div className="account-modal__header">
          <div>
            <h3 id="transaction-form-title">{isEditing ? 'Edit transaction' : 'New transaction'}</h3>
            <p>{isEditing ? 'Update the details of this transaction.' : 'Add the details of your new transaction.'}</p>
          </div>
          <button type="button" className="account-modal__close" aria-label="Close form" onClick={onClose} disabled={saving}>×</button>
        </div>
        <form className="account-form transaction-form" onSubmit={onSubmit}>
          <div className="account-form__fields">
            <div className="field">
              <label htmlFor="transaction-type">Type</label>
              <select id="transaction-type" value={form.type} onChange={event => onTypeChange(event.target.value as TransactionFormValues['type'])}>
                <option value="Expense">Expense</option>
                <option value="Income">Income</option>
              </select>
            </div>
            <div className="field">
              <label htmlFor="transaction-amount">Amount</label>
              <input
                id="transaction-amount"
                inputMode="decimal"
                value={form.amount}
                onChange={event => onFieldChange('amount', event.target.value)}
                required
              />
            </div>
            <div className="field">
              <label htmlFor="transaction-date">Date</label>
              <CalendarDateInput
                id="transaction-date"
                value={dateText}
                onChange={value => {
                  setDateText(value)
                  onFieldChange('date', parseDateEntry(value))
                }}
                required
                calendarDisabled={saving}
                align="right"
              />
            </div>
            <div className="field">
              <label htmlFor="transaction-account">Account</label>
              <select id="transaction-account" value={form.accountId} onChange={event => onFieldChange('accountId', event.target.value)}>
                {accounts.map(account => <option key={account.id} value={account.id}>{account.name}</option>)}
              </select>
            </div>
            <div className="field">
              <label htmlFor="transaction-description">Description</label>
              <input
                id="transaction-description"
                value={form.description}
                onChange={event => onFieldChange('description', event.target.value)}
              />
            </div>
          </div>
          <fieldset className="field category-selection" disabled={saving}>
            <legend>Category</legend>
            <div className="category-picker">
              {categories.filter(category => category.type === form.type).map((category, index) => (
                <div className="category-option-group" key={category.id}>
                  <label className="category-option">
                    <input
                      type="radio"
                      name="transaction-category"
                      value={category.id}
                      checked={form.categoryId === category.id}
                      required={index === 0}
                      onChange={() => onFieldChange('categoryId', category.id)}
                    />
                    <span className="category-option__icon"><CategoryIcon name={getCategoryIconName(category)} /></span>
                    <span className="category-option__name">{category.name}</span>
                  </label>
                  {onDeleteCategory && (
                    <button
                      type="button"
                      className="category-option-delete"
                      aria-label={`Delete ${category.name}`}
                      title={`Delete ${category.name}`}
                      onClick={() => onDeleteCategory(category)}
                    >
                      <svg viewBox="0 0 24 24" aria-hidden="true">
                        <path d="M4 7h16M9 7V4h6v3m-9 0 1 13h10l1-13M10 11v5m4-5v5" />
                      </svg>
                    </button>
                  )}
                </div>
              ))}
              {onAddCategory && (
                <button type="button" className="category-option category-option--add" onClick={onAddCategory}>
                  <span className="category-option__icon" aria-hidden="true">
                    <svg viewBox="0 0 24 24">
                      <path d="M12 5v14M5 12h14" />
                    </svg>
                  </span>
                  <span className="category-option__name">Add category</span>
                </button>
              )}
            </div>
          </fieldset>
          {error && <p className="error" role="alert">{error}</p>}
          <div className="account-modal__footer">
            {isEditing && onDelete && (
              <button
                type="button"
                className="transaction-delete-button"
                onClick={onDelete}
                disabled={saving}
                aria-label="Delete transaction"
                title="Delete transaction"
              >
                <svg viewBox="0 0 24 24" aria-hidden="true">
                  <path d="M5 7h14M10 4h4l1 3H9l1-3ZM8 10v7m4-7v7m4-7v7M6 7l1 13h10l1-13" />
                </svg>
                <span>Delete transaction</span>
              </button>
            )}
            <button type="button" className="account-modal__cancel" onClick={onClose} disabled={saving}>Cancel</button>
            <button className="submit account-form__submit" type="submit" disabled={saving}>
              {saving ? 'Saving...' : isEditing ? 'Save transaction' : 'Add transaction'}
            </button>
          </div>
        </form>
      </div>
    </div>
  )
}
