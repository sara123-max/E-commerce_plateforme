import { z } from 'zod'

/** Same rules as the server (ASP.NET Identity options): checked here only to help the user. */
export const newPasswordSchema = z
  .string()
  .min(8, 'Le mot de passe doit contenir au moins 8 caractères.')
  .max(128, 'Le mot de passe est trop long.')
  .regex(/[A-Z]/, 'Le mot de passe doit contenir au moins une majuscule.')
  .regex(/[a-z]/, 'Le mot de passe doit contenir au moins une minuscule.')
  .regex(/[0-9]/, 'Le mot de passe doit contenir au moins un chiffre.')

export const PASSWORD_HINT =
  '8 caractères minimum, avec une majuscule, une minuscule et un chiffre.'

/** Email or phone, as typed. The server decides which one it is and normalises it. */
export const identifierSchema = z
  .string()
  .trim()
  .min(1, 'Indiquez votre adresse e-mail ou votre numéro de téléphone.')
  .max(256, 'Identifiant trop long.')

/** Same test as the server: the identifier is an email when it contains "@". */
export function looksLikeEmail(identifier: string) {
  return identifier.includes('@')
}
