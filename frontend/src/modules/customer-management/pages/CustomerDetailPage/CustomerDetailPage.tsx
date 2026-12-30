import { Link, useParams } from 'react-router';
import { usePermissions } from '@/core/auth';
import { errorDetail } from '@/core/http';
import { CustomerAccounts } from '@/modules/account-management';
import { CustomerActivity } from '@/modules/transaction-management';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { AuditPanel } from '../../components/AuditPanel/AuditPanel';
import { CustomerProfileCard } from '../../components/CustomerProfileCard/CustomerProfileCard';
import { KycPanel } from '../../components/KycPanel/KycPanel';
import { OnboardingPanel } from '../../components/OnboardingPanel/OnboardingPanel';
import { RelationshipsPanel } from '../../components/RelationshipsPanel/RelationshipsPanel';
import { StatusActions } from '../../components/StatusActions/StatusActions';
import { useCustomer } from '../../hooks/useCustomers';
import { CustomerPermissions as P } from '../../types/customer';

/** Staff: everything about one customer. Their transactions load only when the employee opens them. */
export function CustomerDetailPage() {
  const { customerId } = useParams();
  const customer = useCustomer(customerId);
  const permissions = usePermissions();
  const open = customer.data?.status !== 'Closed';
  const mayEdit =
    open &&
    permissions.has(P.register) &&
    (permissions.has(P.manage) || customer.data?.status === 'Prospect');

  return (
    <>
      <PageHeader
        heading={customer.data?.fullName ?? 'Customer'}
        actions={
          <Link className="button button--secondary" to="/customers">
            Back to customers
          </Link>
        }
      />
      {customer.isPending ? (
        <StateMessage state="loading" message="Loading customer…" />
      ) : customer.isError ? (
        <StateMessage
          state="error"
          message={errorDetail(customer.error, 'The customer could not be loaded.')}
          onRetry={() => void customer.refetch()}
        />
      ) : (
        <div className="stack" key={customer.data.customerId}>
          <CustomerProfileCard
            profile={customer.data}
            actions={
              mayEdit && (
                <Link className="button button--secondary" to="edit">
                  Edit details
                </Link>
              )
            }
          />
          <OnboardingPanel customer={customer.data} canSubmit={permissions.has(P.register)} />
          <KycPanel
            customerId={customer.data.customerId}
            canUpload={open && permissions.has(P.register)}
            canOpen={permissions.has(P.reviewKyc)}
            canReview={open && permissions.has(P.reviewKyc)}
          />
          <CustomerAccounts customerId={customer.data.customerId} />
          <RelationshipsPanel
            customerId={customer.data.customerId}
            staff
            canManage={open && permissions.has(P.manage)}
          />
          <CustomerActivity customerId={customer.data.customerId} />
          {permissions.has(P.manage) && <StatusActions customer={customer.data} />}
          {permissions.has(P.readAudit) && <AuditPanel customerId={customer.data.customerId} />}
        </div>
      )}
    </>
  );
}
