type ActionIconProps = {
  action: 'edit' | 'delete'
}

export default function ActionIcon({ action }: ActionIconProps) {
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
