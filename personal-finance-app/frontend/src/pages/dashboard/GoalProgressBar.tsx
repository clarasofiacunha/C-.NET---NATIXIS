import type { GoalTone } from './goals'

export default function GoalProgressBar({ percent, tone, label }: { percent: number; tone: GoalTone; label: string }) {
  const clamped = Math.min(Math.max(percent, 0), 100)
  return (
    <div
      className={`goal-progress goal-progress--${tone}`}
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={100}
      aria-valuenow={Math.round(clamped)}
    >
      <span style={{ width: `${clamped}%` }} />
    </div>
  )
}
