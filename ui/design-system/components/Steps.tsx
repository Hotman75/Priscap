import './steps.css';

export interface Step {
  /** What to do, in a few words. */
  title: string;
  note?: string;
}

/** What to do with one's hands, in its order. */
export function Steps({ label, steps }: { label: string; steps: readonly Step[] }) {
  return (
    <ol className="list steps" aria-label={label}>
      {steps.map(({ title, note }, index) => (
        <li key={title} className="row">
          <span className="steps-number" aria-hidden>{index + 1}</span>
          <span className="row-text">
            {title}
            {note && <small>{note}</small>}
          </span>
        </li>
      ))}
    </ol>
  );
}
