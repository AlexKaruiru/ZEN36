/** Empty text is "not given". */
export const orNull = (text: string) => text.trim() || null;

/** Are these the same user name? The backend does not mind capitals. */
export const same = (a: string | null | undefined, b: string) => a?.toLowerCase() === b.toLowerCase();
