import { useRef, useState, type FormEvent } from 'react';
import { errorDetail } from '@/core/http';
import { useUploadDocument } from '../../hooks/useCustomers';
import {
  DOCUMENT_TYPE_NAMES,
  DOCUMENT_TYPES,
  MAX_DOCUMENT_BYTES,
  type DocumentType,
} from '../../types/customer';

/** Adds an identity or address document for review. */
export function UploadDocumentForm({ customerId }: { readonly customerId: string }) {
  const upload = useUploadDocument(customerId);
  const fileInput = useRef<HTMLInputElement>(null);
  const [type, setType] = useState<DocumentType>('Passport');
  const [documentNumber, setDocumentNumber] = useState('');
  const [expiresOn, setExpiresOn] = useState('');
  const [file, setFile] = useState<File | null>(null);
  const [error, setError] = useState<string | null>(null);
  const isIdentity = DOCUMENT_TYPES.Identity.includes(type);
  const tooLarge = file !== null && file.size > MAX_DOCUMENT_BYTES;
  const complete =
    file !== null &&
    !tooLarge &&
    (!isIdentity || (documentNumber.trim() !== '' && expiresOn !== ''));

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!file) {
      return;
    }
    setError(null);
    try {
      await upload.mutateAsync({ type, documentNumber: documentNumber.trim(), expiresOn, file });
      setDocumentNumber('');
      setExpiresOn('');
      setFile(null);
      if (fileInput.current) {
        fileInput.current.value = '';
      }
    } catch (e) {
      setError(errorDetail(e, 'The document could not be uploaded.'));
    }
  }

  return (
    <form
      className="stack"
      aria-label="Upload a document"
      onSubmit={(e) => void submit(e)}
      noValidate
    >
      <div className="form-grid">
        <div className="field">
          <label htmlFor="document-type">Document</label>
          <select
            id="document-type"
            value={type}
            onChange={(e) => setType(e.target.value as DocumentType)}
          >
            {(['Identity', 'Address'] as const).map((category) => (
              <optgroup
                key={category}
                label={category === 'Identity' ? 'Proof of identity' : 'Proof of address'}
              >
                {DOCUMENT_TYPES[category].map((t) => (
                  <option key={t} value={t}>
                    {DOCUMENT_TYPE_NAMES[t]}
                  </option>
                ))}
              </optgroup>
            ))}
          </select>
        </div>
        <div className="field">
          <label htmlFor="document-number">
            {isIdentity ? 'Document number' : 'Reference number (optional)'}
          </label>
          <input
            id="document-number"
            value={documentNumber}
            autoComplete="off"
            maxLength={30}
            onChange={(e) => setDocumentNumber(e.target.value)}
            required={isIdentity}
          />
          <span className="field-hint">Only the last four characters are kept.</span>
        </div>
        <div className="field">
          <label htmlFor="document-expiry">
            {isIdentity ? 'Expires on' : 'Expires on (optional)'}
          </label>
          <input
            id="document-expiry"
            type="date"
            value={expiresOn}
            onChange={(e) => setExpiresOn(e.target.value)}
            required={isIdentity}
          />
        </div>
        <div className="field">
          <label htmlFor="document-file">File</label>
          <input
            id="document-file"
            ref={fileInput}
            type="file"
            accept="application/pdf,image/jpeg,image/png"
            onChange={(e) => setFile(e.target.files?.[0] ?? null)}
            required
          />
          <span className="field-hint">PDF, JPEG or PNG, up to 5 MB.</span>
        </div>
      </div>
      {(error ?? tooLarge) && (
        <p className="form-error" role="alert">
          {tooLarge ? 'This file is larger than 5 MB.' : error}
        </p>
      )}
      <div className="form-actions">
        <button type="submit" className="button" disabled={!complete || upload.isPending}>
          {upload.isPending ? 'Uploading…' : 'Upload document'}
        </button>
      </div>
    </form>
  );
}
