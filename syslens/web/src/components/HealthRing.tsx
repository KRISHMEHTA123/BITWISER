interface HealthRingProps {
  score: number;
}

export function HealthRing({ score }: HealthRingProps) {
  const clamped = Math.max(0, Math.min(100, score));
  const radius = 44;
  const circumference = 2 * Math.PI * radius;
  const offset = circumference - (clamped / 100) * circumference;

  const band =
    clamped >= 80
      ? { stroke: "stroke-emerald-500", text: "text-emerald-500", label: "Healthy" }
      : clamped >= 50
        ? { stroke: "stroke-amber-500", text: "text-amber-500", label: "Moderate Load" }
        : { stroke: "stroke-rose-500", text: "text-rose-500", label: "Under Stress" };

  return (
    <div className="flex items-center gap-4">
      <div className="relative h-28 w-28 shrink-0">
        <svg className="h-full w-full -rotate-90" viewBox="0 0 100 100" aria-label={`Health score ${clamped}`}>
          <circle
            cx="50"
            cy="50"
            r={radius}
            fill="none"
            strokeWidth="10"
            className="stroke-slate-200 dark:stroke-slate-800"
          />
          <circle
            cx="50"
            cy="50"
            r={radius}
            fill="none"
            strokeWidth="10"
            strokeLinecap="round"
            strokeDasharray={circumference}
            strokeDashoffset={offset}
            className={`${band.stroke} transition-all duration-500`}
          />
        </svg>
        <div className="absolute inset-0 flex flex-col items-center justify-center">
          <span className={`text-2xl font-bold ${band.text}`}>{clamped}</span>
          <span className="text-[11px] text-slate-500 dark:text-slate-400">/ 100</span>
        </div>
      </div>
      <div>
        <div className={`text-sm font-semibold ${band.text}`}>{band.label}</div>
        <p className="mt-1 text-sm text-slate-600 dark:text-slate-300">
          {clamped >= 80
            ? "Your system is running smoothly with plenty of headroom."
            : clamped >= 50
              ? "Resource usage is elevated. Keep an eye on heavy apps."
              : "High resource pressure detected. Check the top processes below."}
        </p>
      </div>
    </div>
  );
}
