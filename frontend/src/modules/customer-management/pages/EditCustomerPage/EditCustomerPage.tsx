import { Link, useNavigate, useParams } from 'react-router';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { StateMessage } from '@/shared/components/StateMessage/StateMessage';
import { CustomerForm } from '../../components/CustomerForm/CustomerForm';
import { MailingAddressForm } from '../../components/MailingAddress/MailingAddressForm';
import { useCustomer, useUpdateCustomer } from '../../hooks/useCustomers';

/** Staff: change a customer's details. */
export function EditCustomerPage() {
  const { customerId = '' } = useParams();
  const customer = useCustomer(customerId);
  const update = useUpdateCustomer(customerId);
  const navigate = useNavigate();
  const page = `/customers/${customerId}`;

  return (
    <>
      <PageHeader
        heading={customer.data ? `Edit ${customer.data.fullName}` : 'Edit customer'}
        actions={
          <Link className="button button--secondary" to={page}>
            Back to customer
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
        <div className="stack">
          <section className="card stack">
            {customer.data.kycStatus === 'Verified' && (
              <p className="muted small" style={{ margin: 0 }}>
                Changing the name, date of birth or government ID resets the verification: the
                customer&apos;s documents have to be checked again.
              </p>
            )}
            <CustomerForm
              profile={customer.data}
              submitLabel="Save changes"
              onSubmit={async (request) => {
                await update.mutateAsync(request);
                notifications.success('The details were saved.');
                await navigate(page);
              }}
            />
          </section>
          <MailingAddressForm profile={customer.data} />
        </div>
      )}
    </>
  );
}
