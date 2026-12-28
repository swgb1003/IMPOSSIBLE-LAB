// ページの番号の文字。予備のスライド（data-reserve。最後のページの後ろに置く）は枚数に数えず「予備」と出す。
const main = (s) => s.dataset.reserve == null;
export function folioOf(slides, i) {
  const all = [...slides];
  if (all[i] && !main(all[i])) return "予備";
  return `${all.slice(0, i + 1).filter(main).length} / ${all.filter(main).length}`;
}
