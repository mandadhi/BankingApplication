import { useCurrentUser } from '@/core/auth';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { TransactionTabs } from '../../components/Tabs/Tabs';
import { MoneyFlow } from '../../components/MoneyFlow/MoneyFlow';

/** Monthly, quarterly and yearly views of a customer's own money; for auditors, of the whole bank. */
export function MoneyFlowPage() {
  const { data: user } = useCurrentUser();
  const isBank = user?.scope.customerId == null;

  return (
    <>
      <PageHeader
        heading="Money in and out"
        description={
          isBank
            ? 'Credited to and debited from all customer accounts. Days are counted in UTC.'
            : 'What was credited to and debited from your accounts. Days are counted in UTC.'
        }
      />
      <TransactionTabs />
      {user && <MoneyFlow perspective={isBank ? 'bank' : 'customer'} />}
    </>
  );
}
