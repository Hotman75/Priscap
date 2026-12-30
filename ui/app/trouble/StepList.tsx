import { Circle, CircleCheck, CircleMinus, LoaderCircle, TriangleAlert } from 'lucide-react';
import { usePreferences } from '../preferences/preferences';
import { type Findings, steps } from './useTroubleshooting';
import { describeStep, stateOf } from './wording';
import './step-list.css';

const icons = { done: CircleCheck, cause: TriangleAlert, running: LoaderCircle, waiting: Circle, skipped: CircleMinus };

/** What is checked, in its order, and where the search is. */
export function StepList({ findings, at }: { findings: Findings; at: keyof Findings | null }) {
  const { t } = usePreferences();
  return (
    <ol className="list step-list">
      {steps.map((step) => {
        const state = stateOf(step, at, findings[step]);
        const { title, note } = describeStep(step, state, findings[step], t);
        const Icon = icons[state];
        return (
          <li key={step} className={`row step step-${state}`} aria-current={state === 'running' ? 'step' : undefined}>
            <Icon size={20} aria-hidden />
            <span className="row-text">
              <span className="for-screen-readers">{t(`trouble.state.${state}`)} </span>
              {title}
              {note && <small>{note}</small>}
            </span>
          </li>
        );
      })}
    </ol>
  );
}
