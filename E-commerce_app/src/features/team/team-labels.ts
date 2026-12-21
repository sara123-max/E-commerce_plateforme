import type { StoreRole } from '@/features/auth/api/types'
import type { StatusTone } from '@/components/shared/StatusPill'
import type { InvitationStatus, MemberStatus } from './team-api'

/** What each role can do (same rules as the server's RolePermissions), shown when choosing a role. */
export const roleDescriptions: Record<StoreRole, string> = {
  Owner: 'Tous les droits, abonnement compris.',
  Administrator:
    "Gère toute la boutique sauf l'abonnement. Invite les gestionnaires et le service client.",
  ProductManager: 'Produits, catégories et stock.',
  OrderManager:
    'Commandes (statuts, commentaires, bons de commande) et clients.',
  CustomerService: 'Clients, commandes (lecture, commentaires).',
}

/**
 * Roles the signed-in user may give (D52): the Owner gives any role but Owner; an Administrator only the roles
 * below Administrator. The server checks again.
 */
export function invitableRoles(actor: StoreRole | null): StoreRole[] {
  const lower: StoreRole[] = [
    'ProductManager',
    'OrderManager',
    'CustomerService',
  ]
  if (actor === 'Owner' || actor === null) return ['Administrator', ...lower]
  if (actor === 'Administrator') return lower
  return []
}

export const memberStatusLabels: Record<MemberStatus, string> = {
  Active: 'Actif',
  Disabled: 'Désactivé',
  Invited: 'Invité',
}

export const memberStatusTones: Record<MemberStatus, StatusTone> = {
  Active: 'success',
  Disabled: 'danger',
  Invited: 'info',
}

export const invitationStatusLabels: Record<InvitationStatus, string> = {
  Pending: 'En attente',
  Expired: 'Expirée',
  Accepted: 'Acceptée',
  Revoked: 'Annulée',
}

export const invitationStatusTones: Record<InvitationStatus, StatusTone> = {
  Pending: 'info',
  Expired: 'warning',
  Accepted: 'success',
  Revoked: 'neutral',
}
