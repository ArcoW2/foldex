'use strict';
// The choice group (docs/plans/51-PLAN-choice-group-boxes.md 3.1; first used by Show when in Manage sets,
// docs/plans/executed/50-PLAN-source-control-column.md 3.4): a label and the field whose value decides whether other fields apply.
// While the value brings none, a plain row; when it does, a group box whose header is that label and that same field
// (moved, not copied, so its value and focus stay), the fields inside; a splitter under the box when they are a list
// that grows, to make the box higher or lower.

// `label`: its text; `field`: the combo box (or check); `fields`: the elements the value brings, or null for none;
// `list`: { height, resized(px) } when they are a list (the height kept, null: fits them; resized: told the new one).
// Returns the element to put where the row goes.
function choiceGroup(label, field, fields, list = null) {
  const caption = Object.assign(document.createElement('span'), { className: 'cs-caption cg-label', textContent: label });
  const hadFocus = document.activeElement === field;
  let out;
  if (!fields) {
    out = Object.assign(document.createElement('span'), { className: 'cg-row' });
    out.append(caption, field);
  } else {
    const box = Object.assign(document.createElement('fieldset'), { className: 'cg-box' });
    const legend = Object.assign(document.createElement('legend'), { className: 'cg-legend' });
    legend.append(caption, field);
    const inside = Object.assign(document.createElement('div'), { className: 'cg-inside' + (list ? ' cg-list' : '') });
    inside.append(...fields);
    box.append(legend, inside);
    if (list?.height) { box.style.height = `${list.height}px`; box.classList.add('cg-sized'); }
    out = box;
    if (list) {
      const wrap = Object.assign(document.createElement('div'), { className: 'cg-wrap' });
      const split = Object.assign(document.createElement('div'), { className: 'cg-split', title: 'Drag to make the box higher or lower' });
      split.addEventListener('mousedown', e => {
        e.preventDefault();
        const y0 = e.clientY, h0 = box.getBoundingClientRect().height;
        const height = y => Math.round(Math.max(60, h0 + y - y0));
        const move = m => { box.style.height = `${height(m.clientY)}px`; box.classList.add('cg-sized'); };
        const up = m => {
          removeEventListener('mousemove', move);
          removeEventListener('mouseup', up);
          list.resized?.(height(m.clientY));
        };
        addEventListener('mousemove', move);
        addEventListener('mouseup', up);
      });
      wrap.append(box, split);
      out = wrap;
    }
  }
  if (hadFocus) queueMicrotask(() => field.focus());
  return out;
}
