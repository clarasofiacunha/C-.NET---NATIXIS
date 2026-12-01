type MonthPickerProps = {
  monthLabel: string
  onMonthChange: (direction: -1 | 1) => void
  nextDisabled?: boolean
}

export default function MonthPicker({
  monthLabel,
  onMonthChange,
  nextDisabled = false,
}: MonthPickerProps) {
  return (
    <section className="month-picker" aria-label="Select month">
      <button type="button" onClick={() => onMonthChange(-1)} aria-label="Previous month">
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="m15 6-6 6 6 6" />
        </svg>
      </button>
      <strong>{monthLabel}</strong>
      <button type="button" onClick={() => onMonthChange(1)} aria-label="Next month" disabled={nextDisabled}>
        <svg viewBox="0 0 24 24" aria-hidden="true">
          <path d="m9 6 6 6-6 6" />
        </svg>
      </button>
    </section>
  )
}
