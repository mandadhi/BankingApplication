import { usePermissions } from '@/core/auth';
import { SectionTabs } from '@/shared/components/SectionTabs/SectionTabs';
import { TransactionPermissions as P } from '../../types/transaction';

/** The pages of the Transactions section. Customers also have their transfers, which show live progress. */
export function TransactionTabs() {
  const permissions = usePermissions();
  if (!permissions.has(P.browse)) {
    return null;
  }
  return (
    <SectionTabs
      label="Transactions"
      tabs={[
        ...(permissions.has(P.transfer) ? [{ label: 'Transfers', to: '/money/activity' }] : []),
        { label: 'Summary', to: '/transactions' },
        { label: 'History', to: '/transactions/history' },
        { label: 'Money in and out', to: '/transactions/reports' },
        ...(permissions.has(P.readLimits) ? [{ label: 'Limits', to: '/transactions/limits' }] : []),
      ]}
    />
  );
}

/** Customer: the two ways to send money. */
export function SendMoneyTabs() {
  return (
    <SectionTabs
      label="Send money"
      tabs={[
        { label: 'To someone else', to: '/money/send' },
        { label: 'Between my accounts', to: '/transactions/transfer' },
      ]}
    />
  );
}
