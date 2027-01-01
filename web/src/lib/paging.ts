// ?page= is user input: anything but a positive whole number (up to 7 digits) means the first page.
export function parsePage(raw: string | null): number {
  return raw && /^[1-9]\d{0,6}$/.test(raw) ? Number(raw) : 1;
}
