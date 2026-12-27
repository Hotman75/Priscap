import { Component, type ReactNode } from 'react';
import { FailureScreen } from './FailureScreen';

/** Replaces an interface that can no longer be drawn. */
export class FailureBoundary extends Component<{ children: ReactNode }, { failed: boolean }> {
  override state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  override render() {
    return this.state.failed ? <FailureScreen /> : this.props.children;
  }
}
