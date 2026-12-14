import { forwardRef, useImperativeHandle, useRef } from 'react';

export interface SignatureHandle { vide: () => boolean; png: () => string | null; effacer: () => void }

/** Zone de signature au doigt ou à la souris. png() renvoie l'image en base64 sans préfixe. */
const SignaturePad = forwardRef<SignatureHandle>(function SignaturePad(_, ref) {
  const cv = useRef<HTMLCanvasElement>(null);
  const trace = useRef(false);
  const aTrace = useRef(false);

  useImperativeHandle(ref, () => ({
    vide: () => !aTrace.current,
    png: () => (aTrace.current ? cv.current!.toDataURL('image/png').split(',')[1] : null),
    effacer: () => {
      const c = cv.current!;
      c.getContext('2d')!.clearRect(0, 0, c.width, c.height);
      aTrace.current = false;
    }
  }));

  const point = (e: React.PointerEvent<HTMLCanvasElement>) => {
    const c = cv.current!;
    const r = c.getBoundingClientRect();
    return { x: ((e.clientX - r.left) * c.width) / r.width, y: ((e.clientY - r.top) * c.height) / r.height };
  };

  return (
    <canvas
      ref={cv} className="signature" width={600} height={240}
      onPointerDown={e => {
        e.currentTarget.setPointerCapture(e.pointerId);
        trace.current = true;
        const ctx = cv.current!.getContext('2d')!;
        const p = point(e);
        ctx.lineWidth = 3; ctx.lineCap = 'round'; ctx.strokeStyle = '#003D73';
        ctx.beginPath(); ctx.moveTo(p.x, p.y);
      }}
      onPointerMove={e => {
        if (!trace.current) return;
        const ctx = cv.current!.getContext('2d')!;
        const p = point(e);
        ctx.lineTo(p.x, p.y); ctx.stroke();
        aTrace.current = true;
      }}
      onPointerUp={() => { trace.current = false; }}
      onPointerCancel={() => { trace.current = false; }}
    />
  );
});

export default SignaturePad;
