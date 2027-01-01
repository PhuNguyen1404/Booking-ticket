// Route parameters are user input; they are checked here before they reach a query key or a request.

const MAX_INT32 = 2_147_483_647;
const GUID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

// A numeric id as a number, so that query keys match the ids that come back in DTOs; null when it cannot be one.
export function parseId(raw: string | undefined): number | null {
  if (!raw || !/^[1-9]\d{0,9}$/.test(raw)) return null;
  const id = Number(raw);
  return id <= MAX_INT32 ? id : null;
}

export function isGuid(raw: string | undefined): raw is string {
  return raw !== undefined && GUID.test(raw);
}
