import type { PhoneCodeDrawing, PhoneState, ReceivedFile } from './contract.generated';
import type { Handlers, Send } from './fakeCore';

const picture = `data:image/svg+xml,${encodeURIComponent(
  '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 88 88"><path fill="#7fb2d6" d="M0 0h88v88H0z"/><path fill="#4d7a52" d="m0 70 28-32 20 22 14-14 26 28v14H0z"/><circle cx="66" cy="20" r="9" fill="#f6d36b"/></svg>',
)}`;

const files: readonly ReceivedFile[] = [
  { id: 'phone-1', name: 'IMG_2041.jpg', pages: 1, size: 3_355_443, picture },
  { id: 'phone-2', name: 'IMG_2042.jpg', pages: 1, size: 2_936_012, picture },
  { id: 'phone-3', name: 'Train ticket.pdf', pages: 1, size: 184_320, picture: null },
];

const code = drawing();
const ready: PhoneState = { stage: 'ready', network: 'Home', code, files: [], arriving: 0 };

const scenarios: Readonly<Record<string, PhoneState>> = {
  received: { ...ready, files },
  arriving: { ...ready, files: files.slice(0, 1), arriving: 1 },
  first: { ...ready, arriving: 1 },
  many: { ...ready, files: Array.from({ length: 4 }, (_, n) => ({ ...files[0]!, id: `many-${n}`, name: `IMG_${3000 + n}.jpg` })) },
  one: { ...ready, files: files.slice(0, 1) },
  public: { stage: 'publicNetwork', network: 'Home', code: null, files: [], arriving: 0 },
  offline: { stage: 'noNetwork', network: '', code: null, files: [], arriving: 0 },
  blocked: { stage: 'blocked', network: 'Home', code: null, files: [], arriving: 0 },
  expired: { stage: 'expired', network: 'Home', code: null, files: [], arriving: 0 },
};

type PhoneHandlers = Pick<Handlers, Extract<keyof Handlers, `phone.${string}`>>;

/** A computer that a phone can reach, or not, and what the phone has sent to it. */
export function fakePhone(scenario: string | null, dropped: Map<string, string>, send: Send): PhoneHandlers {
  let state = scenarios[scenario ?? ''] ?? ready;
  let openings = 0;
  const turn = (part: Partial<PhoneState>) => {
    state = { ...state, ...part };
    send('phone.changed', state);
    return {};
  };

  return {
    'phone.open': () => {
      // A code that went out is replaced by a new one when it is asked for again.
      openings += 1;
      if (state.stage === 'expired' && openings > 2) {
        state = ready;
      }

      return state;
    },
    'phone.close': () => ({}),
    'phone.remove': ({ id }) => turn({ files: state.files.filter((file) => file.id !== id) }),
    'phone.take': ({ most }) => {
      // Little room here, so that some have to wait.
      const room = scenario === 'many' ? 3 : most;
      const left = state.files.slice(room);
      const taken = state.files.slice(0, room).map((file) => ({ name: file.name, token: `taken-${file.id}` }));
      taken.forEach((file) => dropped.set(file.token, file.name));
      turn({ files: left });
      return { files: taken, left: left.length };
    },
    'phone.networkSettings': () => turn({ stage: 'ready', code }),
  };
}

/** Something that looks like a code, and that leads nowhere. */
function drawing(): PhoneCodeDrawing {
  const size = 29;
  let outline = '';
  let seed = 7;
  const corners = [[0, 0], [size - 7, 0], [0, size - 7]] as const;
  for (let y = 0; y < size; y += 1) {
    for (let x = 0; x < size; x += 1) {
      seed = (seed * 1_103_515_245 + 12_345) % 2_147_483_648;
      const isNearCorner = corners.some(([left, top]) => x >= left - 1 && x <= left + 7 && y >= top - 1 && y <= top + 7);
      if (!isNearCorner && seed > 1_073_741_824) {
        outline += `M${x} ${y}h1v1h-1z`;
      }
    }
  }

  for (const [x, y] of corners) {
    outline += `M${x} ${y}h7v7h-7zM${x + 1} ${y + 1}v5h5v-5zM${x + 2} ${y + 2}h3v3h-3z`;
  }

  return { size, outline };
}
