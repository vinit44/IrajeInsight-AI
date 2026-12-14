import {Search,FileText,ArrowUpRight,BarChart3} from 'lucide-react';
import './SearchDiscovery.css';
export default function SearchDiscovery({items,onPick,active=-1,heading='Related searches',listId='search-discovery',onHover}){
 if(!items.length)return null;
 return <section className="discovery-panel" aria-label={heading}><div className="discovery-heading">{heading}<small>Choose an option</small></div><div id={listId} className="discovery-list">{items.map((item,i)=>{const Icon=item.kind==='Document'||item.kind==='Library'?FileText:item.kind==='Analytics'?BarChart3:Search;return <button type="button" key={item.id} id={`${listId}-${i}`} className={`discovery-option ${active===i?'highlighted':''}`} onMouseEnter={()=>onHover?.(i)} onClick={()=>onPick(item)}><Icon size={18}/><span><strong>{item.label}</strong>{item.detail&&<small>{item.detail}</small>}</span><small className="discovery-kind">{item.kind}</small><ArrowUpRight size={16}/></button>})}</div></section>;
}
