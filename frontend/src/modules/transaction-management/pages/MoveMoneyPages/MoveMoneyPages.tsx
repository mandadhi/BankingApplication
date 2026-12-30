import { TransactionForm } from '../../components/TransactionForm/TransactionForm';

/** Staff: cash paid in at the counter. */
export const DepositPage = () => <TransactionForm operation="deposit" />;

/** Staff: cash paid out at the counter. */
export const WithdrawalPage = () => <TransactionForm operation="withdraw" />;

/** Customer: money between their own accounts. */
export const TransferPage = () => <TransactionForm operation="transfer" />;
