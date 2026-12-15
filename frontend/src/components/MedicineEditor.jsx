import { useEffect, useState } from 'react'
import { api, WITH_FOOD } from '../api'
import Alert from './Alert'

const EMPTY = { name: '', dose: '', times: ['08:00'], withFood: 'Any', startDate: '', endDate: '', notes: '', active: true }

/** CR-030: the structured medicine list (elder: base '/medicines'; family: '/family/elders/{id}/medicines'). */
export default function MedicineEditor({ base, zone }) {
  const [list, setList] = useState(null)
  const [form, setForm] = useState(null) // null = not editing; { id?, ...fields }
  const [error, setError] = useState('')
  const [notice, setNotice] = useState('')
  useEffect(() => { api(base).then(setList).catch(e => setError(e.message)) }, [base])
  const set = key => e => setForm({ ...form, [key]: e.target.value })
  const setTime = (i, v) => setForm({ ...form, times: form.times.map((t, j) => (j === i ? v : t)) })

  const save = async e => {
    e.preventDefault(); setError(''); setNotice('')
    const body = { ...form, startDate: form.startDate || null, endDate: form.endDate || null, times: form.times.filter(Boolean) }
    try {
      const saved = await api(form.id ? `${base}/${form.id}` : base, { method: form.id ? 'PUT' : 'POST', body })
      setList(l => (form.id ? l.map(m => (m.id === saved.id ? saved : m)) : [...l, saved]))
      setForm(null); setNotice(`${saved.name} saved.`)
    } catch (err) { setError(err.message) }
  }

  return (
    <div>
      {notice && <Alert type="success">{notice}</Alert>}
      <Alert>{error}</Alert>
      {list?.length === 0 && !form && <p className="muted">No medicines added yet.</p>}
      {!form && (
        <ul className="dose-list">
          {list?.map(m => (
            <li key={m.id}>
              <span><b>{m.name}</b>{m.dose && ` · ${m.dose}`} · {m.times.join(', ')} {zone}{m.withFood !== 'Any' && ` · ${WITH_FOOD[m.withFood]}`}
                {!m.active && <span className="muted"> (stopped)</span>}</span>
              <button className="btn btn-ghost" onClick={() => setForm({ ...EMPTY, ...m, endDate: m.endDate ?? '' })}>Edit</button>
            </li>
          ))}
        </ul>
      )}
      {!form && <button className="btn btn-lg" onClick={() => setForm({ ...EMPTY })}>＋ Add a medicine</button>}
      {form && (
        <form className="form" onSubmit={save}>
          <label>Medicine name<input required maxLength={100} value={form.name} onChange={set('name')} placeholder="e.g. Metformin" /></label>
          <label>Dose<input maxLength={100} value={form.dose} onChange={set('dose')} placeholder="e.g. 1 tablet 500 mg" /></label>
          <fieldset>
            <legend>Times of day ({zone})</legend>
            {form.times.map((t, i) => (
              <div className="row" key={i}>
                <input type="time" required value={t} onChange={e => setTime(i, e.target.value)} aria-label={`Time ${i + 1}`} style={{ maxWidth: '12rem' }} />
                {form.times.length > 1 && <button type="button" className="btn btn-ghost" onClick={() => setForm({ ...form, times: form.times.filter((_, j) => j !== i) })}>Remove</button>}
              </div>
            ))}
            {form.times.length < 6 && <button type="button" className="btn btn-ghost" onClick={() => setForm({ ...form, times: [...form.times, '20:00'] })}>＋ Another time</button>}
          </fieldset>
          <label>With food<select value={form.withFood} onChange={set('withFood')}>
            {Object.entries(WITH_FOOD).map(([v, t]) => <option key={v} value={v}>{t}</option>)}</select></label>
          <label>Start date (empty = today)<input type="date" value={form.startDate} onChange={set('startDate')} /></label>
          <label>End date (optional)<input type="date" value={form.endDate} onChange={set('endDate')} /></label>
          <label>Notes<input maxLength={300} value={form.notes} onChange={set('notes')} placeholder="e.g. with a full glass of water" /></label>
          {form.id && <label className="toggle"><input type="checkbox" checked={form.active} onChange={e => setForm({ ...form, active: e.target.checked })} /> Still taking this medicine</label>}
          <div className="row">
            <button className="btn btn-lg">Save medicine</button>
            <button type="button" className="btn btn-lg btn-ghost" onClick={() => setForm(null)}>Go back</button>
          </div>
        </form>
      )}
    </div>
  )
}
