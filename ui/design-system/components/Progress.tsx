import './progress.css';

interface Props {
  text: string;
  /** Between 0 and 1. Nothing when the end is not known. */
  value?: number;
}

export function Progress({ text, value }: Props) {
  return (
    <div className="progress" role="status">
      <b>{text}</b>
      <progress aria-label={text} value={value} />
    </div>
  );
}
