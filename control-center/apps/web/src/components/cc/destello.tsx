/** El destello de Jarvis (estrella de cuatro puntas), relleno: el mismo de la barra inferior y del botón del chat. */
export function Destello({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 24 24" fill="currentColor" aria-hidden className={className}>
      <path d="M12 2.5c.9 5.3 3.9 8.4 9.5 9.5-5.6 1.1-8.6 4.2-9.5 9.5-.9-5.3-3.9-8.4-9.5-9.5 5.6-1.1 8.6-4.2 9.5-9.5z" />
    </svg>
  );
}
