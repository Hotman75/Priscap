import './progress.css';

/** For a work whose end is not known. */
export function Progress({ text }: { text: string }) {
  return (
    <div className="progress" role="status">
      <b>{text}</b>
      <progress aria-label={text} />
    </div>
  );
}
