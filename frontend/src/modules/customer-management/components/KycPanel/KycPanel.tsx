import { useState } from 'react';
import { errorDetail } from '@/core/http';
import { notifications } from '@/core/notifications';
import { ReasonAction } from '@/modules/account-management';
import { formatDate } from '@/shared/lib/formatDate';
import { formatDateTime } from '@/shared/lib/formatDateTime';
import { customersApi } from '../../api/customersApi';
import { useCustomerDocuments, useCustomerKyc, useReviewDocument } from '../../hooks/useCustomers';
import { DOCUMENT_TYPE_NAMES, type CustomerDocument, type KycRecord } from '../../types/customer';
import { QuerySection } from '../QuerySection/QuerySection';
import { DocumentStatusBadge, KycBadge } from '../StatusBadges/StatusBadges';
import { UploadDocumentForm } from './UploadDocumentForm';

interface KycPanelProps {
  readonly customerId: string;
  readonly canUpload: boolean;
  /** May open the files. */
  readonly canOpen: boolean;
  readonly canReview: boolean;
}

const BASIS: Record<KycRecord['basis'], string> = {
  Documents: 'Based on documents',
  AccountApproval: 'Verified when the account was approved',
  DetailsChanged: 'Reset because identity details changed',
  Imported: 'Verified before this history existed',
};

/** Identity verification: what is still needed, the documents, and past decisions. */
export function KycPanel({ customerId, canUpload, canOpen, canReview }: KycPanelProps) {
  const kyc = useCustomerKyc(customerId);
  const documents = useCustomerDocuments(customerId);

  return (
    <>
      <QuerySection heading="Identity verification" what="the verification status" query={kyc}>
        {(data) => (
          <div className="stack">
            <div className="row">
              <KycBadge status={data.status} />
              {data.expiresOn && (
                <span className="muted small">Valid until {formatDate(data.expiresOn)}</span>
              )}
            </div>
            <ul className="stack" style={{ listStyle: 'none', margin: 0, padding: 0 }}>
              {data.requirements.map((r) => (
                <li key={r.category} className="spread">
                  <span>
                    {r.category === 'Identity' ? 'Proof of identity' : 'Proof of address'}
                  </span>
                  <DocumentStatusBadge status={r.status} />
                </li>
              ))}
            </ul>
            {data.history.length > 0 && (
              <details>
                <summary>Past decisions ({data.history.length})</summary>
                <ul>
                  {data.history.map((h) => (
                    <li key={`${h.decidedAtUtc}-${h.status}`} className="small">
                      <strong>{h.status}</strong> · {formatDateTime(h.decidedAtUtc)}
                      {h.decidedBy && ` · by ${h.decidedBy}`} · {BASIS[h.basis]}
                      {h.reason && `: ${h.reason}`}
                    </li>
                  ))}
                </ul>
              </details>
            )}
          </div>
        )}
      </QuerySection>
      <QuerySection heading="Documents" what="documents" query={documents}>
        {(data) => (
          <div className="stack">
            {data.length === 0 ? (
              <p className="muted" style={{ margin: 0 }}>
                No documents yet.
              </p>
            ) : (
              data.map((d) => (
                <DocumentRow
                  key={d.documentId}
                  document={d}
                  canOpen={canOpen}
                  canReview={canReview}
                />
              ))
            )}
            {canUpload && <UploadDocumentForm customerId={customerId} />}
          </div>
        )}
      </QuerySection>
    </>
  );
}

interface DocumentRowProps {
  readonly document: CustomerDocument;
  readonly canOpen: boolean;
  readonly canReview: boolean;
}

function DocumentRow({ document: d, canOpen, canReview }: DocumentRowProps) {
  const review = useReviewDocument();
  const [error, setError] = useState<string | null>(null);
  const [opening, setOpening] = useState(false);
  const name = DOCUMENT_TYPE_NAMES[d.type];

  async function decide(rejectBecause?: string) {
    setError(null);
    try {
      await review.mutateAsync({ documentId: d.documentId, rejectBecause });
      notifications.success(rejectBecause ? 'Document rejected.' : 'Document verified.');
    } catch (e) {
      setError(errorDetail(e, 'The decision could not be saved.'));
    }
  }

  async function open() {
    setError(null);
    setOpening(true);
    try {
      saveFile(await customersApi.documentFile(d.documentId), d.fileName);
    } catch (e) {
      setError(errorDetail(e, 'The document could not be opened.'));
    } finally {
      setOpening(false);
    }
  }

  return (
    <article
      className="stack"
      aria-label={`${name}, ${d.fileName}`}
      style={{ borderBlockEnd: '1px solid var(--color-border)', paddingBlockEnd: 'var(--space-3)' }}
    >
      <div className="spread">
        <div>
          <strong>{name}</strong>{' '}
          {d.numberMasked && <span className="mono small">{d.numberMasked}</span>}
          <div className="muted small">
            Uploaded {formatDateTime(d.uploadedAtUtc)}
            {d.uploadedBy && ` by ${d.uploadedBy}`}
            {d.expiresOn && ` · expires ${formatDate(d.expiresOn)}`}
          </div>
          {d.reviewedAtUtc && d.reviewedBy && (
            <div className="muted small">
              Reviewed {formatDateTime(d.reviewedAtUtc)} by {d.reviewedBy}
            </div>
          )}
          {d.rejectionReason && <div className="small">Reason: {d.rejectionReason}</div>}
        </div>
        <DocumentStatusBadge status={d.status} />
      </div>
      {error && (
        <p className="form-error" role="alert">
          {error}
        </p>
      )}
      <div className="row">
        {canOpen && (
          <button
            type="button"
            className="button button--secondary button--small"
            disabled={opening}
            onClick={() => void open()}
          >
            {opening ? 'Downloading…' : 'Download'}
          </button>
        )}
        {canReview && d.status === 'Pending' && (
          <>
            <button
              type="button"
              className="button button--success"
              disabled={review.isPending}
              onClick={() => void decide()}
            >
              Verify
            </button>
            <ReasonAction
              label="Reject"
              confirmLabel="Reject document"
              busy={review.isPending}
              onConfirm={(reason) => void decide(reason)}
            />
          </>
        )}
      </div>
    </article>
  );
}

function saveFile(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  link.click();
  URL.revokeObjectURL(url);
}
