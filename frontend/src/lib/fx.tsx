import { useEffect, useRef, useState, type CSSProperties, type ReactNode } from "react";
import { createPortal } from "react-dom";

const reduced = () => typeof matchMedia !== "undefined" && matchMedia("(prefers-reduced-motion: reduce)").matches;

/** Плавное появление блока при прокрутке. */
export function Reveal({ children, delay = 0, className = "", as: Tag = "div" }: { children: ReactNode; delay?: number; className?: string; as?: "div" | "li" | "section" | "article" }) {
  const ref = useRef<HTMLElement>(null);
  const [on, setOn] = useState(false);
  useEffect(() => {
    const el = ref.current;
    if (!el || reduced() || typeof IntersectionObserver === "undefined") { setOn(true); return; }
    const io = new IntersectionObserver(([e]) => { if (e.isIntersecting) { setOn(true); io.disconnect(); } }, { threshold: 0.12 });
    io.observe(el);
    return () => io.disconnect();
  }, []);
  const Comp = Tag as "div";
  return <Comp ref={ref as never} className={`reveal ${on ? "in" : ""} ${className}`} style={{ "--d": `${delay}ms` } as CSSProperties}>{children}</Comp>;
}

/** Число, которое «набегает» от нуля. */
export function CountUp({ value, duration = 1200, suffix = "" }: { value: number; duration?: number; suffix?: string }) {
  const [n, setN] = useState(reduced() ? value : 0);
  useEffect(() => {
    if (reduced()) { setN(value); return; }
    let raf = 0;
    const t0 = performance.now();
    const tick = (t: number) => {
      const p = Math.min(1, (t - t0) / duration);
      setN(Math.round(value * (1 - Math.pow(1 - p, 3))));
      if (p < 1) raf = requestAnimationFrame(tick);
    };
    raf = requestAnimationFrame(tick);
    return () => cancelAnimationFrame(raf);
  }, [value, duration]);
  return <>{n}{suffix}</>;
}

/** 3D-наклон карточки за курсором. */
export function Tilt({ children, className = "", max = 9 }: { children: ReactNode; className?: string; max?: number }) {
  const ref = useRef<HTMLDivElement>(null);
  const move = (e: React.PointerEvent) => {
    const el = ref.current;
    if (!el || reduced()) return;
    const r = el.getBoundingClientRect();
    const x = (e.clientX - r.left) / r.width - 0.5;
    const y = (e.clientY - r.top) / r.height - 0.5;
    el.style.transform = `perspective(900px) rotateY(${x * max}deg) rotateX(${-y * max}deg) scale(1.015)`;
  };
  const leave = () => { if (ref.current) ref.current.style.transform = ""; };
  return <div ref={ref} onPointerMove={move} onPointerLeave={leave} className={className} style={{ transition: "transform .25s ease-out", willChange: "transform" }}>{children}</div>;
}

const COLORS = ["#d6ff4a", "#4ade9b", "#ffffff", "#1fae78", "#f2cd70"];

/** Полноэкранная анимация выдачи печати: удар печати, ударная волна и конфетти. */
export function SealCelebration({ skill, onClose }: { skill?: string; onClose: () => void }) {
  useEffect(() => {
    const t = setTimeout(onClose, 6000);
    const h = (e: KeyboardEvent) => { if (e.key === "Escape") onClose(); };
    window.addEventListener("keydown", h);
    return () => { clearTimeout(t); window.removeEventListener("keydown", h); };
  }, [onClose]);
  const bits = Array.from({ length: 34 }, (_, i) => {
    const a = (i / 34) * Math.PI * 2 + (i % 3) * 0.2;
    const d = 160 + (i * 37) % 170;
    return { x: Math.cos(a) * d, y: Math.sin(a) * d - 40 + (i % 5) * 18, rot: (i * 97) % 540 - 270, c: COLORS[i % COLORS.length], delay: (i % 6) * 40 };
  });
  return createPortal(
    <div role="dialog" aria-modal="true" aria-label="Навык подтверждён" className="mesh grain fixed inset-0 z-[70] grid place-items-center p-6 text-center text-white" style={{ position: "fixed", inset: 0, animation: "fade-in .3s ease-out both" }} onClick={onClose}>
      <div className="relative">
        <div className="absolute left-1/2 top-[88px] -translate-x-1/2 -translate-y-1/2">
          <span className="shock absolute -left-24 -top-24 block h-48 w-48 rounded-full border-4 border-signal" />
          {bits.map((b, i) => <span key={i} className="confetti-bit" style={{ "--x": `${b.x}px`, "--y": `${b.y}px`, "--rot": `${b.rot}deg`, background: b.c, animationDelay: `${0.6 + b.delay / 1000}s` } as CSSProperties} />)}
        </div>
        <svg width="176" height="176" viewBox="0 0 48 48" className="seal-slam mx-auto text-signal drop-shadow-[0_20px_40px_rgba(214,255,74,.35)]" role="img" aria-label="Печать подтверждения">
          <circle cx="24" cy="24" r="22" fill="currentColor" />
          <circle cx="24" cy="24" r="17.5" fill="none" stroke="#0a1f17" strokeWidth="1.2" strokeDasharray="3 2.4" opacity=".85" />
          <path d="M15.5 24.8l5.6 5.6 11.4-12.6" fill="none" stroke="#0a1f17" strokeWidth="3.4" strokeLinecap="round" strokeLinejoin="round" />
        </svg>
        <div className="mt-8" style={{ animation: "rise .6s ease-out 1s both" }}>
          <div className="eyebrow !text-signal">Навык подтверждён</div>
          {skill && <div className="mt-2 font-serif text-5xl leading-tight sm:text-6xl">{skill}</div>}
          <p className="mx-auto mt-4 max-w-md text-[#b9cbc0]">Эксперт проверил ваше решение. Печать уже в вашем профиле и видна работодателям.</p>
          <button type="button" className="btn-glow mt-8 min-h-12 rounded-md bg-signal px-8 font-semibold text-[#0a1f17]" onClick={onClose}>Отлично</button>
        </div>
      </div>
    </div>,
    document.body,
  );
}
