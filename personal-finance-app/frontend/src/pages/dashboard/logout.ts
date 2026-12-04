import { authRequest } from '../auth/auth'

export async function logoutAndExit(onLogout: () => void): Promise<void> {
  try {
    await authRequest<void>('logout')
  } finally {
    onLogout()
  }
}
