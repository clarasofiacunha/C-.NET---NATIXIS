import { useEffect, useRef, useState } from 'react'
import { monthYear } from './formatters'
import { formatDateForEntry, parseDateEntry } from './dateInputs'

type CalendarDateInputProps = {
  id: string
  value: string
  onChange: (value: string) => void
  minDate?: string
  required?: boolean
  calendarDisabled?: boolean
  align?: 'left' | 'right'
}

const weekdays = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']
const accessibleDate = new Intl.DateTimeFormat('en-GB', {
  weekday: 'long',
  day: 'numeric',
  month: 'long',
  year: 'numeric',
})

function dateFromEntry(value: string) {
  const isoDate = parseDateEntry(value)
  if (!isoDate) return null
  const [year, month, day] = isoDate.split('-').map(Number)
  const date = new Date(0)
  date.setHours(0, 0, 0, 0)
  date.setFullYear(year, month - 1, day)
  return date
}

function dateFromIso(value: string) {
  return dateFromEntry(formatDateForEntry(value))
}

function startOfMonth(date: Date) {
  return new Date(date.getFullYear(), date.getMonth(), 1)
}

function toIsoDate(date: Date) {
  const year = date.getFullYear()
  const month = String(date.getMonth() + 1).padStart(2, '0')
  const day = String(date.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

function toEntryDate(date: Date) {
  return formatDateForEntry(toIsoDate(date))
}

export default function CalendarDateInput({
  id,
  value,
  onChange,
  minDate,
  required = false,
  calendarDisabled = false,
  align = 'left',
}: CalendarDateInputProps) {
  const containerRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)
  const [isOpen, setIsOpen] = useState(false)
  const [visibleMonth, setVisibleMonth] = useState(() => startOfMonth(dateFromEntry(value) ?? dateFromIso(minDate ?? '') ?? new Date()))
  const selectedDate = dateFromEntry(value)
  const selectedIsoDate = selectedDate ? toIsoDate(selectedDate) : ''
  const minimumDate = minDate ? dateFromIso(minDate) : null
  const minimumIsoDate = minimumDate ? toIsoDate(minimumDate) : ''
  const year = visibleMonth.getFullYear()
  const month = visibleMonth.getMonth()
  const firstWeekday = (new Date(year, month, 1).getDay() + 6) % 7
  const daysInMonth = new Date(year, month + 1, 0).getDate()
  const cellCount = Math.ceil((firstWeekday + daysInMonth) / 7) * 7
  const days = Array.from({ length: cellCount }, (_, index) => {
    const day = index - firstWeekday + 1
    return day > 0 && day <= daysInMonth ? day : null
  })
  const firstOfMinimumMonth = minimumDate ? startOfMonth(minimumDate) : null
  const previousMonth = new Date(year, month - 1, 1)
  const previousMonthDisabled = firstOfMinimumMonth !== null && previousMonth < firstOfMinimumMonth
  const monthLabel = monthYear.format(visibleMonth)

  useEffect(() => {
    if (!isOpen) return

    function closeOnOutsidePointer(event: PointerEvent) {
      if (event.target instanceof Node && !containerRef.current?.contains(event.target)) setIsOpen(false)
    }

    function closeOnEscape(event: KeyboardEvent) {
      if (event.key === 'Escape') setIsOpen(false)
    }

    document.addEventListener('pointerdown', closeOnOutsidePointer)
    document.addEventListener('keydown', closeOnEscape)
    return () => {
      document.removeEventListener('pointerdown', closeOnOutsidePointer)
      document.removeEventListener('keydown', closeOnEscape)
    }
  }, [isOpen])

  function openCalendar() {
    const initialDate = selectedDate ?? minimumDate ?? new Date()
    setVisibleMonth(startOfMonth(initialDate))
    setIsOpen(true)
  }

  function selectDate(date: Date) {
    onChange(toEntryDate(date))
    setVisibleMonth(startOfMonth(date))
    setIsOpen(false)
    inputRef.current?.focus()
  }

  return (
    <div className="calendar-date-input" ref={containerRef}>
      <div className="calendar-date-input__field">
        <input
          ref={inputRef}
          id={id}
          type="text"
          inputMode="numeric"
          autoComplete="off"
          placeholder="DD/MM/YYYY"
          maxLength={10}
          pattern="[0-9]{2}/[0-9]{2}/[0-9]{4}"
          value={value}
          onChange={event => onChange(event.target.value)}
          onKeyDown={event => {
            if (event.key === 'ArrowDown') {
              event.preventDefault()
              openCalendar()
            }
          }}
          required={required}
          aria-haspopup="dialog"
          aria-expanded={isOpen}
          aria-controls={`${id}-calendar`}
        />
        <button
          type="button"
          className="calendar-date-input__toggle"
          aria-label={isOpen ? 'Close calendar' : 'Open calendar'}
          aria-expanded={isOpen}
          onClick={() => {
            if (isOpen) setIsOpen(false)
            else openCalendar()
          }}
          disabled={calendarDisabled}
        >
          <svg viewBox="0 0 24 24" aria-hidden="true">
            <rect x="3" y="5" width="18" height="16" rx="2" />
            <path d="M16 3v4M8 3v4M3 10h18" />
          </svg>
        </button>
      </div>
      {isOpen && (
        <div
          id={`${id}-calendar`}
          className={`calendar-date-input__popover${align === 'right' ? ' calendar-date-input__popover--right' : ''}`}
          role="dialog"
          aria-label="Choose a date"
        >
          <div className="calendar-date-input__header">
            <button
              type="button"
              className="calendar-date-input__nav"
              aria-label="Previous month"
              onClick={() => setVisibleMonth(previousMonth)}
              disabled={previousMonthDisabled}
            >
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m15 18-6-6 6-6" /></svg>
            </button>
            <strong aria-live="polite">{monthLabel}</strong>
            <button
              type="button"
              className="calendar-date-input__nav"
              aria-label="Next month"
              onClick={() => setVisibleMonth(new Date(year, month + 1, 1))}
            >
              <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 18 6-6-6-6" /></svg>
            </button>
          </div>
          <div className="calendar-date-input__weekdays" aria-hidden="true">
            {weekdays.map(day => <span key={day}>{day}</span>)}
          </div>
          <div className="calendar-date-input__days" role="group" aria-label={monthLabel}>
            {days.map((day, index) => {
              if (day === null) return <span key={`empty-${index}`} aria-hidden="true" />
              const date = new Date(year, month, day)
              const isoDate = toIsoDate(date)
              const isSelected = isoDate === selectedIsoDate
              const isToday = isoDate === toIsoDate(new Date())
              const isDisabled = Boolean(minimumIsoDate && isoDate < minimumIsoDate)
              const className = [
                'calendar-date-input__day',
                isSelected ? 'calendar-date-input__day--selected' : '',
                isToday ? 'calendar-date-input__day--today' : '',
              ].filter(Boolean).join(' ')

              return (
                <button
                  key={day}
                  type="button"
                  className={className}
                  aria-label={accessibleDate.format(date)}
                  aria-pressed={isSelected}
                  onClick={() => selectDate(date)}
                  disabled={isDisabled}
                >
                  {day}
                </button>
              )
            })}
          </div>
        </div>
      )}
    </div>
  )
}
