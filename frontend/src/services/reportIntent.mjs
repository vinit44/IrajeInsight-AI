// Full input matching only. Preserve all analytics qualifiers and never turn retrieval
// of a stored report into generation. This is a UI convenience, not authorization.
const formats = {pdf:'pdf', excel:'xlsx', xlsx:'xlsx', csv:'csv'};
export function parseReportRequest(raw) {
  const q=raw.trim().replace(/[?.!]$/,'').trim();
  const current=q.match(/^(?:please\s+)?(?:download|export|save)\s+(?:this|current|the current|last|the last)\s+(?:result|results|table|answer)(?:\s+(?:as|in|to)\s+(pdf|excel|xlsx|csv))?$/i);
  if(current)return {kind:'current',format:formats[(current[1]||'csv').toLowerCase()]};
  const prefix=q.match(/^(?:please\s+)?(generate|create|build|export)\s+(.+)$/i);
  if(!prefix)return null;
  let body=prefix[2], format=null;
  const suffix=body.match(/\s+(?:as|in|to)\s+(pdf|excel|xlsx|csv)$/i);
  if(suffix){format=formats[suffix[1].toLowerCase()];body=body.slice(0,suffix.index).trim();}
  const head=body.match(/^(?:(?:a|an|the)\s+)?(?:(pdf|excel|xlsx|csv)\s+)?reports?\b(?:\s+(?:of|on|for|about))?\s*/i);
  if(head){const f=head[1]?formats[head[1].toLowerCase()]:null;if(f&&format&&f!==format)return {kind:'clarify',message:'Please choose one export format.'};format=f||format;body=body.slice(head[0].length).trim();}
  else {
    // E.g. create failed login report for November. Keep the date qualifier.
    const mid=body.match(/^(.*?)\s+(?:(pdf|excel|xlsx|csv)\s+)?report\b(.*)$/i);
    if(mid){const f=mid[2]?formats[mid[2].toLowerCase()]:null;if(f&&format&&f!==format)return {kind:'clarify',message:'Please choose one export format.'};format=f||format;body=(mid[1]+mid[3]).trim();}
    else if(!format)return null;
  }
  if(!body)return {kind:'clarify',message:'Which metric, table or time period should the generated report contain?'};
  return {kind:'generate',format:format||'pdf',question:body};
}
