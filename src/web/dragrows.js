'use strict';
// Rows dragged into another order (docs/plans/51-PLAN-choice-trees.md 3.11), the same in every list: the row dragged
// marked (.dragging), a line in the accent colour where it would be dropped (.drop-line; indented where it would go
// into a group), the list scrolled near its top and bottom edges, Escape cancels. Started from a mousedown on the row's
// grip (.bm-handle, one per row, as high as the row).

// Near the list's top or bottom edge (24 px) the list scrolls (12 px every 40 ms: choices, not measured); `y()` the
// mouse's height now, `moved()` told after a scroll. Returns the function that stops it.
function dragEdgeScroll(list, y, moved = () => {}) {
  const timer = setInterval(() => {
    const b = list.getBoundingClientRect(), at = y();
    const by = at < b.top + 24 ? -12 : at > b.bottom - 24 ? 12 : 0;
    if (!by) return;
    const before = list.scrollTop;
    list.scrollTop += by;
    if (list.scrollTop !== before) moved();
  }, 40);
  return () => clearInterval(timer);
}

// Escape while dragging: `cancel()`, the key kept from the window. Returns the function that stops listening.
function dragEscape(cancel) {
  const key = k => {
    if (k.key !== 'Escape') return;
    k.preventDefault();
    k.stopPropagation();
    cancel();
  };
  addEventListener('keydown', key, true);
  return () => removeEventListener('keydown', key, true);
}

// A row of `list` dragged (the rows: its children with data-movable, each with data-i, its place). `k`: the row's place;
// moved(from, to, group): let go at another place (`to` counted without the row; `group` as groupAt said); options:
// groupAt(to, x): the group a drop at `to` goes into (null: none; the line then indented); still(): let go where it was
// or not moved (a click); changes(to, group): a drop where it is still changes something (into or out of a group);
// allowed(to): whether it may go there; over(m): true while the mouse is over another target than the list (no line;
// the caller marks it); onto(): let go over that target.
function dragRows(e, list, k, moved, { groupAt = () => null, still = () => {}, changes = () => false, allowed = () => true, over = () => false, onto = () => {} } = {}) {
  e.preventDefault();
  const rows = [...list.children].filter(r => r.dataset.movable);
  const row = rows.find(r => +r.dataset.i === k);
  row.classList.add('dragging');
  const line = Object.assign(document.createElement('div'), { className: 'drop-line', hidden: true });
  list.append(line);
  let to = k, y = e.clientY, x = e.clientX, group = null, dragged = false, done = false;
  const place = () => {
    const at = rows.findIndex(r => { const b = r.getBoundingClientRect(); return y < b.top + b.height / 2; });
    to = at < 0 ? +rows[rows.length - 1].dataset.i + 1 : +rows[at].dataset.i;
    const ref = at < 0 ? rows[rows.length - 1] : rows[at];
    line.style.top = `${(at < 0 ? ref.offsetTop + ref.offsetHeight : ref.offsetTop) - 1}px`;
    group = groupAt(to, x);
    line.style.left = group ? '22px' : '0';
    line.hidden = !allowed(to) || (to === k || to === k + 1) && !changes(to, group);   // where it is already (and in the same group)
  };
  const stopScroll = dragEdgeScroll(list, () => y, () => { if (dragged) place(); });
  const end = () => {
    done = true;
    removeEventListener('mousemove', move);
    removeEventListener('mouseup', up);
    stopScroll();
    stopEscape();
    line.remove();
    row.classList.remove('dragging');
  };
  const stopEscape = dragEscape(() => { end(); still(); });
  const move = m => {
    (y = m.clientY, x = m.clientX);
    if (Math.abs(m.clientY - e.clientY) > 4 || Math.abs(m.clientX - e.clientX) > 4) dragged = true;
    if (!dragged) return;
    if (over(m)) line.hidden = true; else place();
  };
  const up = m => {
    if (done) return;
    end();
    if (!dragged) return still();
    if (over(m)) return onto();
    (y = m.clientY, x = m.clientX);
    place();
    if (!allowed(to)) still();
    else if (to !== k && to !== k + 1) moved(k, to > k ? to - 1 : to, group);
    else if (changes(to, group)) moved(k, k, group);   // where it was, but into or out of a group
    else still();   // let go where it was: a click
  };
  addEventListener('mousemove', move);
  addEventListener('mouseup', up);
}
