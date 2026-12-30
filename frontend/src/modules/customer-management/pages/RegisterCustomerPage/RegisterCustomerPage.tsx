import { useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useCurrentUser } from '@/core/auth';
import { notifications } from '@/core/notifications';
import { useBranches } from '@/modules/operations';
import { PageHeader } from '@/shared/components/PageHeader/PageHeader';
import { CustomerForm } from '../../components/CustomerForm/CustomerForm';
import { useRegisterCustomer } from '../../hooks/useCustomers';

/** Staff: register someone at the branch. Documents and the application follow on the customer's page. */
export function RegisterCustomerPage() {
  const scope = useCurrentUser().data?.scope;
  const branches = useBranches();
  const register = useRegisterCustomer();
  const navigate = useNavigate();
  const [chosen, setChosen] = useState('');
  const options = (branches.data ?? []).filter(
    (b) => scope?.isGlobal || scope?.branchCodes.includes(b.code),
  );
  const branchCode = chosen || options[0]?.code || '';

  return (
    <>
      <PageHeader
        heading="Register a customer"
        description="They become an active customer once their documents are verified and their application is approved."
        actions={
          <Link className="button button--secondary" to="/customers">
            Back to customers
          </Link>
        }
      />
      <section className="card">
        <CustomerForm
          profile={null}
          submitLabel="Register customer"
          onSubmit={async (request) => {
            const customer = await register.mutateAsync({ ...request, branchCode });
            notifications.success(`${customer.fullName} is registered.`);
            await navigate(`/customers/${customer.customerId}`);
          }}
        >
          <div className="field field--full">
            <label htmlFor="register-branch">Branch</label>
            <select
              id="register-branch"
              value={branchCode}
              onChange={(e) => setChosen(e.target.value)}
            >
              {options.map((b) => (
                <option key={b.code} value={b.code}>
                  {b.name} ({b.city})
                </option>
              ))}
            </select>
          </div>
        </CustomerForm>
      </section>
    </>
  );
}
