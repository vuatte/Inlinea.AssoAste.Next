import { queryOptions } from '@tanstack/react-query'
import { api } from '@/api'

export interface DestinatarioStaff { id: string; nome: string; email: string; attivo: boolean; pacchetti: number }

export const destinatariStaffQuery = queryOptions({
  queryKey: ['destinatari-staff'],
  queryFn: () => api<DestinatarioStaff[]>('/api/destinatari-staff'),
})
