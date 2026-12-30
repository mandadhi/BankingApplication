import { Link } from 'react-router';

export function ForbiddenPage() {
  return (
    <>
      <h1>Access denied</h1>
      <p>Your role does not include access to this area.</p>
      <Link to="/">Go to home</Link>
    </>
  );
}
