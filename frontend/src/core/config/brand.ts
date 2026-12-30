/** The bank's name, set once in `.env` (VITE_BANK_NAME). index.html reads the same variable for the page title. */
export const BANK_NAME = import.meta.env.VITE_BANK_NAME?.trim() || 'Fabrikam Bank';
