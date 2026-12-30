import { Link } from 'react-router';
import {
  ACCOUNT_TYPE_NAMES,
  useAccountBalance,
  type AccountSummary,
} from '@/modules/account-management';
import { formatMoney } from '@/shared/lib/formatMoney';
import styles from './AccountCard.module.css';

/** A customer's account with its live balance. */
export function AccountCard({ account }: { readonly account: AccountSummary }) {
  const balance = useAccountBalance(account.accountId);
  return (
    <Link to={`/money/accounts/${account.accountId}`} className={styles.card}>
      <span className={styles.type}>
        {ACCOUNT_TYPE_NAMES[account.accountTypeCode] ?? account.accountTypeCode}
      </span>
      <span className={styles.number}>{account.maskedAccountNumber}</span>
      <span className={styles.balance}>
        {balance.data
          ? formatMoney(balance.data.ledgerBalance, balance.data.currency)
          : balance.isError
            ? 'Balance unavailable'
            : '…'}
      </span>
      <span className={styles.caption}>
        {account.status === 'Frozen'
          ? 'Temporarily blocked: contact your branch'
          : balance.data
            ? `Available ${formatMoney(balance.data.availableBalance, balance.data.currency)}`
            : account.currency}
      </span>
    </Link>
  );
}
