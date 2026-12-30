import { useState } from 'react';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { humanize } from '@/shared/lib/humanize';
import { useCustomerAuditHistory } from '../../hooks/useCustomers';
import { DOCUMENT_TYPE_NAMES, type DocumentType } from '../../types/customer';
import { Pager } from '../Pager/Pager';
import { QuerySection } from '../QuerySection/QuerySection';

/** Some entries only name the kind of document. */
const describe = (details: string | null) =>
  DOCUMENT_TYPE_NAMES[details as DocumentType] ?? details;

/** Managers and auditors: who did what to this customer. */
export function AuditPanel({ customerId }: { readonly customerId: string }) {
  const [page, setPage] = useState(1);
  const history = useCustomerAuditHistory(customerId, page);

  return (
    <QuerySection heading="History" what="the history" query={history}>
      {(data) =>
        data.items.length === 0 ? (
          <p className="muted" style={{ margin: 0 }}>
            Nothing recorded yet.
          </p>
        ) : (
          <>
            <div className="table-wrap">
              <table className="table">
                <caption className="visually-hidden">Changes to this customer</caption>
                <thead>
                  <tr>
                    <th scope="col">When</th>
                    <th scope="col">What</th>
                    <th scope="col">Details</th>
                    <th scope="col">Who</th>
                  </tr>
                </thead>
                <tbody>
                  {data.items.map((a) => (
                    <tr key={`${a.occurredAtUtc}-${a.action}-${a.relatedId ?? ''}`}>
                      <td>{formatDateTime(a.occurredAtUtc)}</td>
                      <td>{humanize(a.action).replace(/^Kyc/, 'KYC')}</td>
                      <td>{describe(a.details)}</td>
                      <td>{a.actor}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            {data.totalPages > 1 && (
              <Pager page={page} totalPages={data.totalPages} onChange={setPage} />
            )}
          </>
        )
      }
    </QuerySection>
  );
}
