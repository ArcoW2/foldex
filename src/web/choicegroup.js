'use strict';
// The choice tree (docs/plans/51-PLAN-choice-trees.md 3.1; first used by Show when in Manage sets,
// docs/plans/executed/50-PLAN-source-control-column.md 3.4): a field whose value decides whether other fields apply, and
// those fields (or labels that show something of its value) as its children: under it, indented, joined to it by tree
// lines as the folder tree draws them (app.css .cg-*); while its value brings none, the row alone. A splitter under
// children that are a list, to make their room higher or lower.

// `head`: the field's row; `kids`: the elements its value brings (null or none: the row alone); `list`: { height,
// resized(px) } when they are a list (the height kept, null: fits them; resized: told the new one). Returns the element
// to put where the row goes.
function choiceTree(head, kids, list = null) {
  if (!kids?.length) return head;
  const tree = Object.assign(document.createElement('div'), { className: 'cg-tree' });
  const box = Object.assign(document.createElement('div'), { className: 'cg-kids' + (list ? ' cg-list' : '') });
  for (const k of kids) {
    const kid = Object.assign(document.createElement('div'), { className: 'cg-kid' });
    kid.append(k);
    box.append(kid);
  }
  tree.append(head, box);
  choiceTreeShown(tree);
  if (list?.height) { box.style.height = `${list.height}px`; box.classList.add('cg-sized'); }
  if (list) {
    const split = Object.assign(document.createElement('div'), { className: 'cg-split', title: 'Drag to make this higher or lower' });
    split.addEventListener('mousedown', e => {
      e.preventDefault();
      const y0 = e.clientY, h0 = box.getBoundingClientRect().height;
      const height = y => Math.round(Math.max(40, h0 + y - y0));
      const move = m => { box.style.height = `${height(m.clientY)}px`; box.classList.add('cg-sized'); };
      const up = m => {
        removeEventListener('mousemove', move);
        removeEventListener('mouseup', up);
        list.resized?.(height(m.clientY));
      };
      addEventListener('mousemove', move);
      addEventListener('mouseup', up);
    });
    tree.append(split);
  }
  return tree;
}

// After children were hidden or shown (their .cg-kid's `hidden`; a page that keeps its rows and shows those that apply):
// the tree's line ends at the last child shown; with none shown, no tree under the field.
function choiceTreeShown(tree) {
  const kids = [...tree.querySelectorAll(':scope > .cg-kids > .cg-kid')];
  const shown = kids.filter(k => !k.hidden);
  for (const k of kids) k.classList.toggle('cg-last', k === shown.at(-1));
  tree.querySelector(':scope > .cg-kids').hidden = !shown.length;
}

// The same for a label and its field (a combo box or a check), as a row: `fields` its children, or null for none. The
// field stays one element (its value and focus stay); it keeps the focus when the page draws the tree anew.
function choiceGroup(label, field, fields, list = null) {
  const caption = Object.assign(document.createElement('span'), { className: 'cs-caption cg-label', textContent: label });
  const hadFocus = document.activeElement === field;
  const row = Object.assign(document.createElement('span'), { className: 'cg-row' });
  row.append(caption, field);
  const out = choiceTree(row, fields, list);
  if (hadFocus) queueMicrotask(() => field.focus());
  return out;
}
