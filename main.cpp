#include <cmath>
#include <algorithm>
#include <SDL.h>
#include <SDL_ttf.h>
#include <SDL_image.h>
#include <SDL_mixer.h>
#include <nlohmann/json.hpp>
#include <lua.h>
#include <lualib.h>
#include <luacode.h>
#include <map>
#include <memory>
#include <string>
#include <vector>
using json = nlohmann::json;

struct Node {
  int id; std::string cls, name, text, image;
  float x=0,y=0,w=100,h=100; float sx=0,sy=0,sw=0,sh=0; int layer=1,order=0,corner=0,maxCells=0; float cell[4]={0,100,0,100},pad[4]={0,5,0,5}; SDL_Color c{255,255,255,255}, tc{0,0,0,255};  float ax=0,ay=0,rad[8]={0,8,0,8,0,8,0,8};
    float alpha=1;
  int tx=0,ty=0,hAlign=0,vAlign=0,smode=0,channel=-1; float shx=4,shy=4,spread=0,blur=6,volume=1;
  bool looped=false,autoPlay=false,listens=false,solid=false; int scaleType=0; std::vector<int> touching; std::string audio;
  int size=24; bool vis=true, dirty=true; std::vector<Node*> kids; SDL_Texture* tex=nullptr;
};
static std::vector<std::unique_ptr<Node>> pool; static Node* root=nullptr;
static SDL_Renderer* R; static lua_State* L; static json game;
static std::string base="data/", pending; static bool quitReq=false;
static std::map<int,TTF_Font*> fonts;
static std::map<std::string,Mix_Chunk*> sounds;

static std::string readFile(const std::string& p){
  size_t n=0; void* d=SDL_LoadFile((base+p).c_str(),&n); std::string s;
  if(d){ s.assign((char*)d,n); SDL_free(d);} return s; }
static SDL_Color hexc(const std::string& s){
  unsigned v=0; if(s.size()>=7) v=std::stoul(s.substr(1,6),nullptr,16);
  return {(Uint8)(v>>16),(Uint8)(v>>8),(Uint8)v,255}; }
static TTF_Font* font(int sz){ auto& f=fonts[sz];
  if(!f) f=TTF_OpenFont((base+"assets/font.ttf").c_str(),sz);
  if(!f) f=TTF_OpenFont("C:/Windows/Fonts/segoeui.ttf",sz);
  if(!f) f=TTF_OpenFont("/system/fonts/Roboto-Regular.ttf",sz);
  return f; }

static void stopSound(Node* n){
  if(n->channel>=0 && Mix_Playing(n->channel) && Mix_GetChunk(n->channel)==sounds[n->audio]) Mix_HaltChannel(n->channel);
  n->channel=-1; }
static void playSound(Node* n){
  if(n->audio.empty()) return;
  auto& c=sounds[n->audio];
  if(!c) c=Mix_LoadWAV_RW(SDL_RWFromFile((base+n->audio).c_str(),"rb"),1);
  if(!c){ SDL_Log("Audio: %s",Mix_GetError()); return; }
  stopSound(n); n->channel=Mix_PlayChannel(-1,c,n->looped?-1:0);
  if(n->channel>=0) Mix_Volume(n->channel,(int)(n->volume*MIX_MAX_VOLUME)); }

static Node* build(const json& j){
  auto* n=new Node; pool.emplace_back(n); n->id=(int)pool.size();
  n->cls=j.value("class","Frame"); n->name=j.value("name","");
  n->x=j.value("x",0.f); n->y=j.value("y",0.f); n->w=j.value("w",100.f); n->h=j.value("h",100.f);
  n->c=hexc(j.value("color","#ffffff")); n->tc=hexc(j.value("textColor","#000000"));
  n->text=j.value("text",""); n->size=j.value("textSize",24); n->image=j.value("image","");
  n->vis=j.value("visible",true);  n->sx=j.value("scaleX",0.f); n->sy=j.value("scaleY",0.f); n->sw=j.value("scaleW",0.f); n->sh=j.value("scaleH",0.f);
  n->alpha=j.value("alpha",1.f);
  n->layer=j.value("layer",1); n->order=j.value("layoutOrder",0);
  n->corner=j.value("startCorner",0); n->maxCells=j.value("fillDirectionMaxCells",0);
  for(int i=0;i<4;i++){ if(j.contains("cell")) n->cell[i]=j["cell"][i]; if(j.contains("pad")) n->pad[i]=j["pad"][i]; }
  n->ax=j.value("anchorX",0.f); n->ay=j.value("anchorY",0.f);
  if(j.contains("radii")) for(int i=0;i<8;i++) n->rad[i]=j["radii"][i];
  n->tx=j.value("textX",0); n->ty=j.value("textY",0); n->hAlign=j.value("hAlign",0); n->vAlign=j.value("vAlign",0);
  n->shx=j.value("shadowX",4.f); n->shy=j.value("shadowY",4.f); n->spread=j.value("spread",0.f); n->blur=j.value("blur",6.f);
  n->smode=j.value("shadowMode",0); n->audio=j.value("audio",""); n->volume=j.value("volume",1.f);
  n->looped=j.value("looped",false); n->autoPlay=j.value("autoPlay",false);
  n->solid=j.value("canCollide",false); n->scaleType=j.value("scaleType",0);
  if(j.contains("children")) for(auto& k:j["children"]) n->kids.push_back(build(k));
  return n; }

// ---- Lua bridge ----
static Node* N(lua_State* S){ int id=luaL_checkinteger(S,1); return (id>=1&&id<=(int)pool.size())?pool[id-1].get():nullptr; }
static int l_get(lua_State* S){
  Node* n=N(S); std::string k=luaL_checkstring(S,2); if(!n) return 0;
    if(k=="ScaleX")lua_pushnumber(S,n->sx); else if(k=="ScaleY")lua_pushnumber(S,n->sy);
  else if(k=="ScaleW")lua_pushnumber(S,n->sw); else if(k=="ScaleH")lua_pushnumber(S,n->sh);
  else if(k=="x")lua_pushnumber(S,n->x); else if(k=="y")lua_pushnumber(S,n->y);
  else if(k=="w")lua_pushnumber(S,n->w); else if(k=="h")lua_pushnumber(S,n->h);
  else if(k=="Text")lua_pushstring(S,n->text.c_str()); else if(k=="Name")lua_pushstring(S,n->name.c_str());
  else if(k=="Opacity")lua_pushnumber(S,n->alpha);
  else if(k=="Volume")lua_pushnumber(S,n->volume); else if(k=="Looped")lua_pushboolean(S,n->looped);
  else if(k=="CanCollide")lua_pushboolean(S,n->solid);
  else if(k=="AnchorX")lua_pushnumber(S,n->ax); else if(k=="AnchorY")lua_pushnumber(S,n->ay);
  else if(k=="Visible")lua_pushboolean(S,n->vis);  else if(k=="Layer")lua_pushinteger(S,n->layer); else if(k=="LayoutOrder")lua_pushinteger(S,n->order); else return 0; return 1; }
static void move(Node* n,bool horizontal,float value);
static int l_set(lua_State* S){
  Node* n=N(S); std::string k=luaL_checkstring(S,2); if(!n) return 0;
    if(k=="ScaleX")n->sx=luaL_checknumber(S,3); else if(k=="ScaleY")n->sy=luaL_checknumber(S,3);
  else if(k=="ScaleW")n->sw=luaL_checknumber(S,3); else if(k=="ScaleH")n->sh=luaL_checknumber(S,3);
  else if(k=="x")move(n,true,luaL_checknumber(S,3)); else if(k=="y")move(n,false,luaL_checknumber(S,3));
  else if(k=="w")n->w=luaL_checknumber(S,3); else if(k=="h")n->h=luaL_checknumber(S,3);
  else if(k=="Text"){std::string v=luaL_checkstring(S,3); if(v!=n->text){n->text=v;n->dirty=true;}}
  else if(k=="Opacity")n->alpha=luaL_checknumber(S,3);
  else if(k=="Volume"){ n->volume=std::min(std::max((float)luaL_checknumber(S,3),0.f),1.f);
    if(n->channel>=0) Mix_Volume(n->channel,(int)(n->volume*MIX_MAX_VOLUME)); }
  else if(k=="Looped")n->looped=lua_toboolean(S,3);
  else if(k=="CanCollide")n->solid=lua_toboolean(S,3);
  else if(k=="AnchorX")n->ax=luaL_checknumber(S,3); else if(k=="AnchorY")n->ay=luaL_checknumber(S,3);
  else if(k=="Layer")n->layer=luaL_checkinteger(S,3); else if(k=="LayoutOrder")n->order=luaL_checkinteger(S,3);
  else if(k=="TextSize"){n->size=luaL_checkinteger(S,3);n->dirty=true;}
  else if(k=="Image"){n->image=luaL_checkstring(S,3);n->dirty=true;}
  else if(k=="Color")n->c=hexc(luaL_checkstring(S,3));
  else if(k=="TextColor")n->tc=hexc(luaL_checkstring(S,3));
  else if(k=="Visible")n->vis=lua_toboolean(S,3); return 0; }
static Node* find(Node* n,const std::string& s){
  if(n->name==s) return n; for(auto* k:n->kids) if(auto* r=find(k,s)) return r; return nullptr; }
static int l_find(lua_State* S){ Node* n=root?find(root,luaL_checkstring(S,1)):nullptr; if(n) lua_pushinteger(S,n->id); else lua_pushnil(S); return 1; }
static int l_child(lua_State* S){ Node* n=N(S); std::string k=luaL_checkstring(S,2);
  if(n) for(auto* c:n->kids) if(c->name==k){ lua_pushinteger(S,c->id); return 1; }
  lua_pushnil(S); return 1; }
static int l_children(lua_State* S){ Node* n=N(S); lua_newtable(S); int i=1;
  if(n) for(auto* c:n->kids){ lua_pushinteger(S,c->id); lua_rawseti(S,-2,i++); }
  return 1; }
static int l_parent(lua_State* S){ Node* n=N(S);
  for(auto& p:pool) if(p.get()!=root) for(auto* c:p->kids) if(c==n){ lua_pushinteger(S,p->id); return 1; }
  lua_pushnil(S); return 1; }
static int l_play(lua_State* S){ if(Node* n=N(S)) playSound(n); return 0; }
static int l_stop(lua_State* S){ if(Node* n=N(S)) stopSound(n); return 0; }
static int l_listen(lua_State* S){ if(Node* n=N(S)) n->listens=true; return 0; }
static int l_load(lua_State* S){ pending=luaL_checkstring(S,1); return 0; }
static int l_quit(lua_State*){ quitReq=true; return 0; }
static int l_key(lua_State* S){ auto* ks=SDL_GetKeyboardState(nullptr);
  lua_pushboolean(S, ks[SDL_GetScancodeFromName(luaL_checkstring(S,1))]); return 1; }

static const char* PRELUDE = R"(
local cb, cache = {}, {}
local MT, methods = {}, {}
local function wrap(id) if not id then return nil end
  if not cache[id] then cache[id]=setmetatable({id=id},MT) end return cache[id] end
function methods.FindFirstChild(self,name) return wrap(__child(rawget(self,"id"),name)) end
function methods.GetChildren(self) local t={}
  for i,id in ipairs(__children(rawget(self,"id"))) do t[i]=wrap(id) end return t end
function methods.Play(self) __play(rawget(self,"id")) end
function methods.Stop(self) __stop(rawget(self,"id")) end
function MT.__index(t,k)
  if methods[k] then return methods[k] end
  local id=rawget(t,"id")
  if k=="Parent" then return wrap(__parent(id)) end
  local v=__get(id,k)
  if v~=nil then return v end
  return wrap(__child(id,k)) end
function MT.__newindex(t,k,v)
  if type(v)=="function" then cb[rawget(t,"id")..k]=v if k=="OnCollision" then __listen(rawget(t,"id")) end else __set(rawget(t,"id"),k,v) end end
Engine = { LoadScene=__load, Quit=__quit, KeyDown=__key }
function Engine.Find(n)
  if type(n)~="string" then return n end
  local obj=wrap(__find(n)) if obj then return obj end
  local parts=string.split(n,".")
  obj=wrap(__find(parts[1]))
  for i=2,#parts do if not obj then return nil end obj=obj:FindFirstChild(parts[i]) end
  return obj end
-- Scripts, events and Update each run as a coroutine, so sleep() pauses only that one.
local waiting, updating = {}, nil
local function resume(job,...)
  local ok,delay=coroutine.resume(job.co,...)
  if not ok then error(delay,0) end
  if coroutine.status(job.co)=="suspended" then
    job.left=tonumber(delay) or 0 job.passed=0 table.insert(waiting,job) end end
function __spawn(f,...)
  local job={co=coroutine.create(f)} resume(job,...) return job.co end
function spawn(f,...) return __spawn(f,...) end
function sleep(seconds) return coroutine.yield(seconds) end
task={wait=sleep,spawn=spawn}
function __step(dt)
  local due={}
  for i=#waiting,1,-1 do
    local job=waiting[i] job.left-=dt job.passed+=dt
    if job.left<=0 then table.insert(due,1,table.remove(waiting,i)) end end
  for _,job in ipairs(due) do resume(job,job.passed) end
  -- a new Update only starts once the previous one has finished
  if Update and (not updating or coroutine.status(updating)=="dead") then
    local ok,err=pcall(function() updating=__spawn(Update,dt) end)
    if not ok then Update=nil error(err,0) end end end
function __reset() cb={} cache={} waiting={} updating=nil Update=nil end
function __fire(id,ev,other) local f=cb[id..ev] if f then __spawn(f,wrap(other)) return true end return false end
setmetatable(_G,{__index=function(_,name) return wrap(__find(name)) end})
)";

static bool run(const std::string& src,const char* name){
  size_t n; char* bc=luau_compile(src.data(),src.size(),nullptr,&n);
  int r=luau_load(L,name,bc,n,0); free(bc);
  if(r==0 && std::string(name)!="prelude"){ lua_getglobal(L,"__spawn"); lua_insert(L,-2); r=lua_pcall(L,1,0,0); }
  else if(r==0) r=lua_pcall(L,0,0,0);
  if(r!=0){ SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR,"Script error",lua_tostring(L,-1),nullptr); lua_pop(L,1); return false; }
  return true; }

static void loadScene(const std::string& name){
  for(auto& n:pool) if(n->tex) SDL_DestroyTexture(n->tex);
  pool.clear(); root=nullptr; Mix_HaltChannel(-1); lua_getglobal(L,"__reset"); lua_pcall(L,0,0,0);
  for(auto& s:game["scenes"]) if(s["name"]==name){
    root=new Node; pool.emplace_back(root); root->id=1; root->cls="Scene";
    if(s.contains("children")) for(auto& k:s["children"]) root->kids.push_back(build(k));
    for(auto& n:pool) if(n->autoPlay) playSound(n.get());
    std::string sc=s.value("script",""); if(!sc.empty()) run(readFile(sc),sc.c_str());
    return; }
  SDL_Log("Scene not found: %s",name.c_str()); }

static SDL_FRect screen;
static SDL_FRect place(Node* n,const SDL_FRect& p){
  float w=p.w*n->sw+n->w, h=p.h*n->sh+n->h;
 return {p.x+p.w*n->sx+n->x-w*n->ax, p.y+p.h*n->sy+n->y-h*n->ay, w, h}; }

using Items=std::vector<std::pair<Node*,SDL_FRect>>;
static bool isGui(const Node* n){ return n->cls=="Frame"||n->cls=="TextLabel"||n->cls=="ImageLabel"; }
static Items layout(const std::vector<Node*>& kids,const SDL_FRect& p){
  Node* g=nullptr; std::vector<Node*> v; Items o;
  for(auto* k:kids){ if(k->cls=="ListLayout") g=g?g:k; else if(isGui(k)&&k->vis) v.push_back(k); }
  float cw=0,ch=0,px=0,py=0,top=p.y; int cols=1, count=(int)v.size();
  if(g){ std::stable_sort(v.begin(),v.end(),[](Node* a,Node* b){return a->order<b->order;});
    cw=p.w*g->cell[0]+g->cell[1]; ch=p.h*g->cell[2]+g->cell[3];
    px=p.w*g->pad[0]+g->pad[1]; py=p.h*g->pad[2]+g->pad[3];
    if(cw+px>0) cols=std::max(1,(int)((p.w+px)/(cw+px)+0.001f));
    if(g->maxCells>0) cols=std::min(cols,g->maxCells);
    int rows=(count+cols-1)/cols; top=p.y+(p.h-(rows*(ch+py)-py))*g->vAlign/2; }
  for(int i=0;i<count;i++){
    if(!g){ o.push_back({v[i],place(v[i],p)}); continue; }
    int inRow=std::min(cols,count-i/cols*cols); float left=p.x+(p.w-(inRow*(cw+px)-px))*g->hAlign/2;
    o.push_back({v[i],{left+(i%cols)*(cw+px), top+(i/cols)*(ch+py), cw, ch}}); }
  std::stable_sort(o.begin(),o.end(),[](const auto& a,const auto& b){return a.first->layer<b.first->layer;});
  return o; }

static void corners(Node* n,const SDL_FRect& a,float c[4]){
  float m=std::max(0.f,std::min(a.w,a.h));
  for(int i=0;i<4;i++) c[i]=0;
  for(auto* k:n->kids) if(k->cls=="Corner"){
    for(int i=0;i<4;i++) c[i]=std::min(std::max(m*k->rad[i*2]+k->rad[i*2+1],0.f),m/2);
    break; } }

// Cuts a convex polygon at one edge of a tile.
static std::vector<SDL_FPoint> cut(const std::vector<SDL_FPoint>& in,bool isX,float edge,float side){
  std::vector<SDL_FPoint> out;
  for(size_t i=0;i<in.size();i++){
    SDL_FPoint p=in[i], q=in[(i+1)%in.size()];
    float dp=((isX?p.x:p.y)-edge)*side, dq=((isX?q.x:q.y)-edge)*side;
    if(dp>=0) out.push_back(p);
    if((dp>=0)!=(dq>=0)){ float t=dp/(dp-dq); out.push_back({p.x+(q.x-p.x)*t, p.y+(q.y-p.y)*t}); } }
  return out; }

// tw/th = tile size; 0 stretches the texture over the whole element.
static void shape(const SDL_FRect& a,const float c[4],SDL_Texture* t,SDL_Color col,float tw=0,float th=0){
  if(a.w<=0||a.h<=0) return;
  if(tw<=0||th<=0){ tw=a.w; th=a.h; }
  std::vector<SDL_FPoint> outline;
  for(int i=0;i<4;i++){
    float cx=(i==1||i==2)?a.x+a.w-c[i]:a.x+c[i], cy=i>=2?a.y+a.h-c[i]:a.y+c[i];
    for(int s=0;s<=8;s++){ float g=(180+i*90+s*11.25f)*3.14159265f/180;
      outline.push_back({cx+std::cos(g)*c[i], cy+std::sin(g)*c[i]}); } }
  int cols=(int)std::ceil(a.w/tw-0.001f), rows=(int)std::ceil(a.h/th-0.001f);
  for(int y=0;y<rows;y++) for(int x=0;x<cols;x++){
    float left=a.x+x*tw, top=a.y+y*th;
    auto poly=outline;
    if(cols*rows>1) poly=cut(cut(cut(cut(outline,true,left,1),true,left+tw,-1),false,top,1),false,top+th,-1);
    if(poly.size()<3) continue;
    std::vector<SDL_Vertex> v; std::vector<int> idx;
    for(auto& p:poly) v.push_back({p,col,{std::min(std::max((p.x-left)/tw,0.f),1.f), std::min(std::max((p.y-top)/th,0.f),1.f)}});
    for(int i=1;i+1<(int)v.size();i++){ idx.push_back(0); idx.push_back(i); idx.push_back(i+1); }
    SDL_RenderGeometry(R,t,v.data(),(int)v.size(),idx.data(),(int)idx.size()); } }

static bool inside(Node* n,const SDL_FRect& a,float x,float y){
  if(x<a.x||y<a.y||x>=a.x+a.w||y>=a.y+a.h) return false;
  float c[4]; corners(n,a,c);
  for(int i=0;i<4;i++){ bool right=i==1||i==2, bottom=i>=2;
    float cx=right?a.x+a.w-c[i]:a.x+c[i], cy=bottom?a.y+a.h-c[i]:a.y+c[i];
    if((right?x>cx:x<cx)&&(bottom?y>cy:y<cy)&&(x-cx)*(x-cx)+(y-cy)*(y-cy)>c[i]*c[i]) return false; }
  return true; }

static Uint8 byteA(float a){ return (Uint8)(std::min(std::max(a,0.f),1.f)*255); }
static float layerAlpha(float a,int layers){ return 1-std::pow(1-std::min(a,0.99f),1.f/layers); }

// Text is rendered white once, then tinted, so the same texture also draws its shadow.
static void text(Node* n,const SDL_FRect& a,float dx,float dy,SDL_Color col,Uint8 alpha){
  if(n->dirty){ if(n->tex)SDL_DestroyTexture(n->tex); n->tex=nullptr;
    if(auto* f=font(n->size)){ auto* s=TTF_RenderUTF8_Blended(f,n->text.c_str(),{255,255,255,255});
      if(s){ n->tex=SDL_CreateTextureFromSurface(R,s); SDL_FreeSurface(s);} } n->dirty=false; }
  if(!n->tex) return;
  int w,h; SDL_QueryTexture(n->tex,0,0,&w,&h);
  SDL_FRect d{a.x+(a.w-w)*n->tx/2+dx, a.y+(a.h-h)*n->ty/2+dy, (float)w, (float)h};
  SDL_SetTextureColorMod(n->tex,col.r,col.g,col.b); SDL_SetTextureAlphaMod(n->tex,alpha);
  SDL_RenderCopyF(R,n->tex,0,&d); }

static void shadow(Node* n,Node* s,const SDL_FRect& a){
  if(s->smode==1){
    if(n->cls!="TextLabel") return;
    float rad=std::max(0.f,s->spread+s->blur/2); int count=rad>0?8:0;
    Uint8 al=byteA(count?layerAlpha(s->alpha,4):s->alpha);
    for(int k=0;k<=count;k++){ float g=k*6.2831853f/8, r=k<count?rad:0;
      text(n,a,s->shx+std::cos(g)*r,s->shy+std::sin(g)*r,s->c,al); }
    return; }
  int layers=s->blur>0?8:1; SDL_Color col{s->c.r,s->c.g,s->c.b,byteA(layers==1?s->alpha:layerAlpha(s->alpha,layers))};
  float c[4]; corners(n,a,c);
  for(int k=0;k<layers;k++){
    float grow=s->spread+(layers==1?0:s->blur*(k/(layers-1.f)-0.5f));
    SDL_FRect box{a.x+s->shx-grow, a.y+s->shy-grow, a.w+grow*2, a.h+grow*2};
    float r[4]; for(int i=0;i<4;i++) r[i]=c[i]>0?std::max(0.f,std::min(c[i]+grow,std::min(box.w,box.h)/2)):0;
    shape(box,r,nullptr,col); } }

static void draw(Node* n,const SDL_FRect& a){
  for(auto* k:n->kids) if(k->cls=="Shadow"&&k->vis) shadow(n,k,a);
  Uint8 A=byteA(n->alpha); float c[4]; corners(n,a,c);
  if(n->cls=="Frame") shape(a,c,nullptr,{n->c.r,n->c.g,n->c.b,A});
  else if(n->cls=="TextLabel") text(n,a,0,0,n->tc,A);
  else if(n->cls=="ImageLabel"){
    if(n->dirty){ if(n->tex)SDL_DestroyTexture(n->tex);
      n->tex=IMG_LoadTexture_RW(R,SDL_RWFromFile((base+n->image).c_str(),"rb"),1); n->dirty=false; }
    if(n->tex){ SDL_SetTextureBlendMode(n->tex,SDL_BLENDMODE_BLEND); int tw=0,th=0; if(n->scaleType==1) SDL_QueryTexture(n->tex,0,0,&tw,&th);
      shape(a,c,n->tex,{255,255,255,A},(float)tw,(float)th); } }
  for(auto& [k,kr]:layout(n->kids,a)) draw(k,kr); }
static void order(Node* n,const SDL_FRect& a,Items& o){
  o.push_back({n,a}); for(auto& [c,cr]:layout(n->kids,a)) order(c,cr,o); }
static void click(float mx,float my){
  Items o; for(auto& [k,kr]:layout(root->kids,screen)) order(k,kr,o);
  for(int i=(int)o.size()-1;i>=0;--i){ auto& [n,r]=o[i];
        if(inside(n,r,mx,my)){
      lua_getglobal(L,"__fire"); lua_pushinteger(L,n->id); lua_pushstring(L,"OnClick");
      bool h=lua_pcall(L,2,1,0)==0&&lua_toboolean(L,-1); lua_pop(L,1); if(h) return; } } }

static bool contains(Node* a,Node* b){
  for(auto* k:a->kids) if(k==b||contains(k,b)) return true;
  return false; }
// Moves along one axis and stops at the first solid object in the way.
static void move(Node* n,bool horizontal,float value){
  float& pos=horizontal?n->x:n->y; float d=value-pos;
  if(n->solid&&root&&d!=0){
    Items o; for(auto& [k,kr]:layout(root->kids,screen)) order(k,kr,o);
    const SDL_FRect* a=nullptr; for(auto& [m,r]:o) if(m==n) a=&r;
    if(a) for(auto& [m,b]:o){
      if(m==n||!m->solid||contains(n,m)||contains(m,n)) continue;
      bool inLine=horizontal ? a->y<b.y+b.h-0.01f && b.y<a->y+a->h-0.01f : a->x<b.x+b.w-0.01f && b.x<a->x+a->w-0.01f;
      if(!inLine) continue;
      float lo=horizontal?a->x:a->y, hi=lo+(horizontal?a->w:a->h);
      float blo=horizontal?b.x:b.y, bhi=blo+(horizontal?b.w:b.h);
      if(d>0&&hi<=blo+0.01f) d=std::min(d,blo-hi);
      if(d<0&&lo>=bhi-0.01f) d=std::max(d,bhi-lo); } }
  pos+=d; }
static void collisions(){
  Items o; for(auto& [k,kr]:layout(root->kids,screen)) order(k,kr,o);
  for(auto& p:pool){ Node* n=p.get(); if(!n->listens) continue;
    const SDL_FRect* a=nullptr; for(auto& [m,r]:o) if(m==n) a=&r;
    std::vector<int> now;
    if(a) for(auto& [m,b]:o){
      if(m==n||contains(n,m)||contains(m,n)) continue;
      float t=(n->solid&&m->solid)?0.5f:0;   // solid objects touch without overlapping
      if(a->x<b.x+b.w+t && b.x<a->x+a->w+t && a->y<b.y+b.h+t && b.y<a->y+a->h+t) now.push_back(m->id); }
    std::vector<int> before=n->touching; n->touching=now;
    for(int id:now){
      if(std::find(before.begin(),before.end(),id)!=before.end()) continue;
      lua_getglobal(L,"__fire"); lua_pushinteger(L,n->id); lua_pushstring(L,"OnCollision"); lua_pushinteger(L,id);
      if(lua_pcall(L,3,1,0)!=0){ n->listens=false; SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR,"Script error",lua_tostring(L,-1),nullptr); }
      lua_pop(L,1); } } }

int main(int argc,char** argv){
  if(argc>1){ base=argv[1]; if(base.back()!='/'&&base.back()!='\\') base+='/'; }
  SDL_Init(SDL_INIT_VIDEO); TTF_Init(); IMG_Init(IMG_INIT_PNG|IMG_INIT_JPG);
  SDL_InitSubSystem(SDL_INIT_AUDIO); Mix_Init(MIX_INIT_MP3|MIX_INIT_OGG);
  if(Mix_OpenAudio(44100,MIX_DEFAULT_FORMAT,2,2048)!=0) SDL_Log("Audio: %s",Mix_GetError());
  Mix_AllocateChannels(32);
  game=json::parse(readFile("game.json"),nullptr,false);
  if(game.is_discarded()){ SDL_Log("Cannot read game.json in %s",base.c_str()); return 1; }
  int W=game.value("width",800),H=game.value("height",600);  screen={0,0,(float)W,(float)H};
  auto* win=SDL_CreateWindow(game.value("name","Game").c_str(),SDL_WINDOWPOS_CENTERED,SDL_WINDOWPOS_CENTERED,W,H,SDL_WINDOW_RESIZABLE);
  R=SDL_CreateRenderer(win,-1,SDL_RENDERER_ACCELERATED|SDL_RENDERER_PRESENTVSYNC);
  SDL_RenderSetLogicalSize(R,W,H);
  SDL_SetRenderDrawBlendMode(R,SDL_BLENDMODE_BLEND);
  L=luaL_newstate(); luaL_openlibs(L);
  lua_pushcfunction(L,l_get,"get"); lua_setglobal(L,"__get");
  lua_pushcfunction(L,l_set,"set"); lua_setglobal(L,"__set");
  lua_pushcfunction(L,l_find,"find"); lua_setglobal(L,"__find");
  lua_pushcfunction(L,l_load,"load"); lua_setglobal(L,"__load");
  lua_pushcfunction(L,l_quit,"quit"); lua_setglobal(L,"__quit");
  lua_pushcfunction(L,l_key,"key"); lua_setglobal(L,"__key");
  lua_pushcfunction(L,l_play,"play"); lua_setglobal(L,"__play");
  lua_pushcfunction(L,l_stop,"stop"); lua_setglobal(L,"__stop");
  lua_pushcfunction(L,l_listen,"listen"); lua_setglobal(L,"__listen");
  lua_pushcfunction(L,l_child,"child"); lua_setglobal(L,"__child");
  lua_pushcfunction(L,l_children,"children"); lua_setglobal(L,"__children");
  lua_pushcfunction(L,l_parent,"parent"); lua_setglobal(L,"__parent");
  run(PRELUDE,"prelude"); loadScene(game.value("startScene","")); 
  Uint64 last=SDL_GetPerformanceCounter();
  while(!quitReq){
    SDL_Event e; while(SDL_PollEvent(&e)){
      if(e.type==SDL_QUIT) quitReq=true;
      if(e.type==SDL_MOUSEBUTTONDOWN){ if(root) click((float)e.button.x,(float)e.button.y); } }
    if(!pending.empty()){ auto s=pending; pending.clear(); loadScene(s); }
    Uint64 now=SDL_GetPerformanceCounter(); double dt=(now-last)/(double)SDL_GetPerformanceFrequency(); last=now;
    lua_getglobal(L,"__step"); lua_pushnumber(L,dt); if(lua_pcall(L,1,0,0)!=0){SDL_ShowSimpleMessageBox(SDL_MESSAGEBOX_ERROR,"Script error",lua_tostring(L,-1),nullptr);lua_pop(L,1);}
    if(root) collisions();
    SDL_SetRenderDrawColor(R,0,0,0,255); SDL_RenderClear(R); if(root) for(auto& [k,kr]:layout(root->kids,screen)) draw(k,kr); SDL_RenderPresent(R); }
  return 0; }
