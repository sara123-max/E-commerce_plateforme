/** French labels of the audit log (D49). Unknown codes are shown as they are. */

export const actionLabels: Record<string, string> = {
  'Registration.Started': 'Inscription commencée',
  'Registration.Verified': 'Inscription vérifiée',
  'Registration.VerificationFailed': 'Code d’inscription erroné',
  'Account.Created': 'Compte créé',
  'Store.Created': 'Boutique créée',
  'StoreMember.Added': 'Membre ajouté',
  'StoreMember.Disabled': 'Membre désactivé',
  'StoreMember.Enabled': 'Membre réactivé',
  'StoreMember.Removed': 'Membre retiré',
  'Invitation.Sent': 'Invitation envoyée',
  'Invitation.Resent': 'Invitation renvoyée',
  'Invitation.Revoked': 'Invitation annulée',
  'Invitation.Accepted': 'Invitation acceptée',
  'Homepage.Updated': "Page d'accueil publiée",
  'Homepage.AutomaticEnabled': "Page d'accueil automatique activée",
  'Homepage.AutomaticDisabled': "Page d'accueil personnalisée remise en ligne",
  'Invitation.AcceptFailed': 'Invitation refusée (lien invalide)',
  'Auth.StoreSwitched': 'Changement de boutique',
  'Auth.LoginSucceeded': 'Connexion',
  'Auth.LoginFailed': 'Connexion refusée',
  'Auth.AccountLocked': 'Compte bloqué (trop de tentatives)',
  'Auth.RefreshTokenReused': 'Session réutilisée (sécurité)',
  'Auth.SessionsRevoked': 'Sessions fermées',
  'Auth.Logout': 'Déconnexion',
  'Password.ResetRequested': 'Mot de passe oublié',
  'Password.ResetCompleted': 'Mot de passe changé',
  'Password.ResetFailed': 'Changement de mot de passe refusé',
  'Admin.StoreAccess.Opened': 'Accès support ouvert',
  'Admin.StoreAccess.Request': 'Action de l’accès support',
  'Order.Created': 'Commande passée',
  'Order.StatusChanged': 'Statut de commande changé',
  'Order.CommentAdded': 'Commentaire interne ajouté',
  'Customer.Renamed': 'Client renommé',
  'Customer.Blocked': 'Client bloqué',
  'Customer.Unblocked': 'Client débloqué',
  'Plan.Created': 'Formule créée',
  'Plan.Updated': 'Formule modifiée',
  'Plan.Activated': 'Formule activée',
  'Plan.Deactivated': 'Formule désactivée',
  'Subscription.Requested': 'Formule demandée',
  'Subscription.RequestWithdrawn': 'Demande de formule annulée',
  'Subscription.PaymentConfirmed': 'Paiement confirmé',
  'Subscription.CancellationRequested': 'Abonnement résilié',
  'Subscription.Ended': 'Période terminée',
  'Store.Suspended': 'Boutique suspendue',
  'Store.Reactivated': 'Boutique réactivée',
  'Data.Updated': 'Modification',
  'Data.Deleted': 'Suppression',
}

export const entityLabels: Record<string, string> = {
  Store: 'Boutique',
  StoreMember: 'Membre',
  Category: 'Catégorie',
  Product: 'Produit',
  ProductVariant: 'Variante',
  ProductImage: 'Photo',
  DeliveryMethod: 'Mode de livraison',
  Coupon: 'Coupon',
  Customer: 'Client',
  CustomerAddress: 'Adresse client',
  Order: 'Commande',
  Subscription: 'Abonnement',
  Plan: 'Formule',
  HttpRequest: 'Requête',
}

/** Families for the filter ("Data." = every automatic change / deletion). */
export const actionFamilies: { value: string; label: string }[] = [
  { value: '', label: 'Toutes les actions' },
  { value: 'Data.', label: 'Modifications et suppressions' },
  { value: 'Order.', label: 'Commandes' },
  { value: 'Auth.', label: 'Connexions' },
  { value: 'Customer.', label: 'Clients' },
  { value: 'Subscription.', label: 'Abonnement' },
  { value: 'Admin.', label: 'Accès support' },
  { value: 'Store.', label: 'Boutique' },
  { value: 'StoreMember.', label: 'Membres' },
]

export function actionLabel(action: string) {
  return actionLabels[action] ?? action
}

export function entityLabel(type: string | null, id: string | null) {
  if (!type) return '—'
  const name = entityLabels[type] ?? type
  return id ? `${name} #${id}` : name
}

/** Parses a JSON object of values ("{"Name":"Robes"}"); anything else gives null. */
export function parseValues(
  json: string | null
): Record<string, unknown> | null {
  if (!json) return null
  try {
    const value: unknown = JSON.parse(json)
    return value && typeof value === 'object' && !Array.isArray(value)
      ? (value as Record<string, unknown>)
      : null
  } catch {
    return null
  }
}

/** A stored value as readable text. */
export function formatValue(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—'
  if (typeof value === 'boolean') return value ? 'Oui' : 'Non'
  if (typeof value === 'object') return JSON.stringify(value)
  return String(value)
}
