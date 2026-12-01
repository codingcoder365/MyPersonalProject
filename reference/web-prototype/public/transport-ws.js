/* Network layer for the self-hosted version: talks to server.js over a WebSocket. */
(function(){
'use strict';
let hint='Friends open this game’s address on their phone or PC and tap “Join a game”.';
window.LD_TRANSPORT={
  get joinHint(){ return hint; },
  unavailableText:'Couldn’t reach the game server. Is server.js still running?',
  async init(){
    try{ const r=await fetch('/info'); const j=await r.json(); if(j.urls && j.urls.length) hint=`Friends on the same Wi-Fi open ${j.urls[0]} on their phone and tap “Join a game”.`; }catch(e){}
    return true;
  },
  join(code){
    return new Promise((resolve,reject)=>{
      const ws=new WebSocket((location.protocol==='https:'?'wss://':'ws://')+location.host+'/ws');
      const handlers={}, peerFns=[]; let peers=[], done=false;
      const send=o=>{ if(ws.readyState===1) ws.send(JSON.stringify(o)); };
      const W={ me:null,
        emit:(t,d)=>send({op:'emit', topic:t, data:d||{}}),
        emitTo:(peer,t,d)=>send({op:'emit', topic:t, data:Object.assign({},d,{to:peer}), to:peer}),
        on:(t,fn)=>{ (handlers[t]=handlers[t]||[]).push(fn); },
        presence:p=>send({op:'presence', p}),
        peers:()=>peers,
        onPeers:fn=>{ peerFns.push(fn); },
        leave:()=>{ try{ ws.close(); }catch(e){} }
      };
      ws.onopen=()=>send({op:'join', room:code});
      ws.onmessage=ev=>{
        let m; try{ m=JSON.parse(ev.data); }catch(e){ return; }
        if(m.op==='you'){ W.me=m.you; if(!done){ done=true; resolve(W); } }
        else if(m.op==='peers'){
          const old=peers;
          peers=m.peers.map(p=>({peer:p.peer, presence:p.presence||{}, isMe:p.peer===W.me}));
          const left=old.filter(o=>!peers.some(p=>p.peer===o.peer)).map(o=>o.peer);
          peerFns.forEach(f=>f({left}));
        }
        else if(m.op==='msg') (handlers[m.topic]||[]).forEach(f=>f({peer:m.peer, data:m.data||{}}));
      };
      ws.onerror=()=>{ if(!done){ done=true; reject(new Error('connect')); } };
      ws.onclose=()=>{ if(done && window.LD_onNetError) window.LD_onNetError('closed'); };
    });
  }
};
})();
