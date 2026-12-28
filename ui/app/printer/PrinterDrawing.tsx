export function PrinterDrawing() {
  return (
    <svg viewBox="0 0 320 210" aria-hidden>
      <ellipse cx="160" cy="196" rx="128" ry="7" fill="var(--drawing-shadow)" />
      <path d="M70 42 82 16q2-5 8-5h140q6 0 8 5l12 26z" fill="var(--drawing-dark)" />
      <path d="M96 34l7-14h114l7 14z" fill="var(--drawing-paper)" />
      <rect x="30" y="40" width="260" height="42" rx="9" fill="var(--drawing-top)" />
      <path d="M30 66h260" stroke="var(--drawing-dark)" strokeWidth="1.5" />
      <path d="M36 80h248q8 0 8 8v78q0 10-10 10H38q-10 0-10-10V88q0-8 8-8z" fill="var(--drawing-body)" />
      <rect x="118" y="90" width="84" height="38" rx="4" fill="var(--drawing-slot)" />
      <rect x="124" y="96" width="50" height="26" rx="2" fill="var(--drawing-screen)" />
      <circle cx="188" cy="109" r="5" fill="none" stroke="var(--drawing-text)" strokeWidth="1.5" />
      <circle cx="264" cy="108" r="3.5" fill="var(--drawing-light)" />
      <path d="M66 140h188v26H66z" fill="var(--drawing-slot)" />
      <path d="M78 154h164l12 30H66z" fill="var(--drawing-paper)" />
      <path d="M96 164h92M94 171h120" stroke="var(--drawing-text)" strokeWidth="2.5" />
      <path d="M58 182h204v6q0 4-4 4H62q-4 0-4-4z" fill="var(--drawing-dark)" />
    </svg>
  );
}
