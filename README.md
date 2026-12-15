# 무단횡단 금지! (Don't Jaywalk)

강남대학교 게임프로그래밍 기말 개인 프로젝트  
**Unity 6 (`6000.3.11f1`, URP 3D)** 기반의 3D 아케이드 생존·점수형 게임입니다.

---

## 1. 게임 소개
*길 건너 친구들(Crossy Road)* 스타일의 4방향 그리드 이동을 기반으로, **신호등 횡단보도·무단횡단 수배(0~5단계)·경찰차 폭주 단속**이라는 고유 규칙을 결합한 무한 전진 생존 게임입니다.

- **목표**: 자동차, 고속 경찰차, KTX 기차, 강물과 뒤에서 추격하는 카메라를 피해 최대한 멀리 전진하며 최고 점수를 경신합니다.
- **하이리스크·하이리턴**: 차량 신호가 초록불일 때 횡단보도를 건너면 **무단횡단 보너스(+5점)**를 얻지만 **수배 단계(0~5)**가 올라가 전방 도로에 초고속 경찰차가 출몰합니다. 반대로 빨간불(정차 신호)에 건너면 안전하며 수배 단계가 1 감소합니다.

---

## 2. 실행 방법 및 조작법

### 실행 방법
- **빌드 실행**: 제출된 빌드 압축 파일 해제 후 `DonotJaywalking.exe` 실행
- **에디터 실행**: Unity Hub에서 `DonotJaywalking` 폴더를 **Unity `6000.3.11f1`**으로 열고 `Assets/Scenes/Main.unity` 씬 실행

### 조작법
| 입력 키 | 동작 |
| :--- | :--- |
| `W / A / S / D` 또는 방향키 | 4방향 1칸 점프 이동 (입력 버퍼링 지원) |
| `Space` 또는 `Left Shift` | 2칸 순간 대시 (쿨타임 3초 · 단독 입력 시 전진, 방향키 동시 입력 시 해당 방향 대시) |
| `ESC` | 일시정지 / 이어하기 |
| `R` | 일시정지 및 게임오버 화면에서 즉시 재시작 |

---

## 3. 주요 구현 기능
- **절차적 무한 맵 & 오브젝트 풀링 (`MapGenerator`, `PoolManager`)**: 플레이어 전진에 따라 앞쪽 지형 5종(인도, 일반 차도, 신호등 횡단보도, 기찻길, 강)을 무한 생성하고 지나간 타일·차량·장애물을 풀로 회수. 연속 안전지대 소프트락(뒤주) 방지 알고리즘 적용.
- **신호등 횡단보도 & 수배/경찰 단속 (`CrosswalkLane`, `WantedManager`, `RoadLane`)**: 차량 신호(빨간불 정차 2초 / 초록불 주행 5초)에 따른 무단횡단 판정(+5점, 수배 0~5단계), 수배 단계별 경찰차 출몰 확률(15%~85%) 및 속도 가속, 수배 상승 시 전방 차선 즉시 출동, 차량 간 안전거리 유지.
- **대시 & 아슬아슬 회피 콤보 (`PlayerController`)**: 55ms 동시 입력 유예 윈도우(Chord Window) 기반 대시, 차량/기차 근접 회피 및 대시 뛰어넘기 시 연속 콤보(5초 유지 및 전용 페이드아웃 UI).
- **강 & 통나무 탑승 (`RiverLane`, `LogMover`)**: 통나무 개별 랜덤 속도 및 겹침 방지, `SetParent` 대신 속도 동기화 및 부드러운 슬롯 정렬(`Lerp`), 강 이탈 위험 경계 부표 표시.
- **수집 아이템 3종 (`CollectibleItem`)**: 코인(+3점), 피버 별(3초 완전 무적 + 황금 오라 + 차량 돌파 +5점 + 종료 0.5초 안전 유예), 수배 면제 보석(수배 -2 감소).
- **사운드 & UI (`SoundManager`, `GameUIManager`)**: 타이틀/인게임 BGM 분리, 일시정지·게임오버 연동, 효과음별 개별 볼륨 제어, 플로팅 알림 애니메이션, `PlayerPrefs` 최고 점수 저장.

---

## 4. 프로젝트 폴더 구조 (`DonotJaywalking/Assets/Scripts`)
```text
Assets/Scripts/
├── Core/
│   ├── GameManager.cs          # 게임 상태(Ready/Playing/Paused/GameOver), 점수·최고기록, 재시작
│   ├── PoolManager.cs          # 프리팹 기반 오브젝트 풀링 매니저
│   ├── WantedManager.cs        # 무단횡단 수배 단계(0~5) 및 경찰차 확률/속도 관리
│   └── SoundManager.cs         # 타이틀/인게임 BGM 및 10종 효과음·개별 볼륨 관리
├── Player/
│   ├── PlayerController.cs     # 그리드 이동, 대시, 아슬아슬 콤보, 피버 무적, 통나무/충돌 판정
│   └── CharacterProceduralAnimator.cs # 캐릭터 T-포즈 해제, 스쿼시·스트레치 및 점프 워들 연출
├── Map/
│   ├── LaneBase.cs             # 모든 지형 라인 공통 부모 클래스
│   ├── MapGenerator.cs         # 무한 맵 생성/회수 및 거리별 난이도 조절
│   ├── SafeZoneLane.cs         # 인도 장애물 배치, 경계 숲 및 소프트락 방지
│   ├── RoadLane.cs             # 차도 차량/경찰차/아이템 스폰 및 차량 간 안전거리 유지
│   ├── CrosswalkLane.cs        # 신호등 횡단보도, 흰 줄무늬 생성 및 신호 위반 판정
│   ├── RailLane.cs             # 기찻길 철로 타일링, 경보등 전조 연출 및 KTX 통과
│   └── RiverLane.cs            # 강 통나무 스폰, 겹침 방지 및 위험 경계 부표 생성
├── Obstacle/
│   ├── VehicleMover.cs         # 차량/경찰차/기차 주행, 신호 정차 및 0.3초 출발 유예
│   ├── LogMover.cs             # 통나무 주행, 충돌 범위 및 슬롯 정렬 계산
│   └── CollectibleItem.cs      # 코인, 피버 별, 수배 면제 보석 아이템
├── Camera/
│   └── CameraFollow.cs         # 전진 여유 데드존(6칸) 및 점수 비례 자동 스크롤 추적
└── UI/
    └── GameUIManager.cs        # 타이틀/HUD/일시정지/게임오버 전환, 콤보 5초 페이드아웃 & 플로팅 알림
```

---

## 5. 외부 에셋 · 폰트 · 사운드 출처
- **3D 모델 (CC0, 재배포 허용)**: [Kenney.nl](https://kenney.nl/assets) — `Car Kit`, `Blocky Characters`, `City Kit (Roads)`, `Nature Kit`, `Train Kit`, `Platformer Kit`
- **효과음 일부 (CC0, 재배포 허용)**: [Kenney.nl Audio](https://kenney.nl/assets?q=audio) — `Digital Audio`, `Impact Sounds`, `Interface Sounds`
- **직접 합성 효과음**: `sfx_fever_smash.wav`, `sfx_police_siren.wav`, `sfx_train_warning_clean.wav` (Python `wave` 모듈로 직접 생성)
- **BGM**: `blues.mp3`, `upbeatoverworld.wav` (무료 게임용 배경음악)
- **한글 폰트**: 본 프로젝트에는 넥슨이 제공한 **메이플스토리 서체 (`Maplestory Bold`)**가 적용되어 있습니다.
