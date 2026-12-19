/**
 * Saves a file the app received (e.g. the order's PDF receipt) under the given name, as if the user had
 * clicked a download link. The temporary address is released right after.
 */
export function saveFile(file: Blob, fileName: string) {
  const url = URL.createObjectURL(file)
  const link = document.createElement('a')
  link.href = url
  link.download = fileName
  link.rel = 'noopener'
  document.body.appendChild(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 0)
}
