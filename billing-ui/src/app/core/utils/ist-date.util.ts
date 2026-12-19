export function getTodayIstDateString(): string {
  return new Date().toLocaleDateString('en-CA', { timeZone: 'Asia/Kolkata' });
}

export function getCurrentMonthStartIstDateString(): string {
  const today = getTodayIstDateString();
  return `${today.slice(0, 8)}01`;
}
