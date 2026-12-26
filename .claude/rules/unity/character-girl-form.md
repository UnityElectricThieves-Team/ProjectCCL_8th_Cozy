---
paths:
  - "Project_Cozy/Assets/Scripts/Character/Modules/VisualModule.cs"
  - "Project_Cozy/Assets/Scripts/Character/States/TransformState.cs"
  - "Project_Cozy/Assets/Scripts/Character/ReadyGlow.cs"
  - "Project_Cozy/Assets/Scripts/Character/BaseCharacterController.cs"
  - "Project_Cozy/Assets/Editor/CharacterAtlasBuilder.cs"
  - "Project_Cozy/Assets/Prefabs/Characters/**"
  - "Project_Cozy/Assets/Resources/GirlForms/**"
  - "Project_Cozy/Assets/Art/Characters/*/Image/**"
---

# 소녀 그림 불러오기와 변신 가능 반짝임

## 소녀 그림은 변신할 때만 메모리에 올립니다

소녀 그림은 캐릭터마다 수십 MB인데, 대부분의 시간은 동물입니다. 늘 떠 있는 게임이라 쓰지 않는 그림까지 상주시키지 않습니다. 변신에 들어갈 때 불러오기 시작하고, 동물로 돌아오면 조금 뒤에 놓습니다. 불러오고 놓는 곳은 `VisualModule` 하나입니다.

- **씬과 프리팹은 소녀 그림을 직접 참조하지 않습니다.** 소녀 클립 세트(오버라이드 컨트롤러)는 `Assets/Resources/GirlForms/`에 두고, 프리팹에는 `Resources` 경로만 적습니다. 어디서든 하나라도 직접 참조하면 그 캐릭터의 소녀 그림이 씬과 함께 올라옵니다. 오류는 나지 않고 메모리만 늘어서 알아채기 어렵습니다. 배리언트의 Visual에 처음 들어 있는 그림도 동물 그림으로 둡니다.
- **동물 시트와 소녀 시트는 아틀라스를 나눕니다.** 아틀라스는 그림 한 장만 써도 통째로 올라옵니다. 이름이 `animal_`로 시작하는 시트가 `_Animal` 아틀라스로 갑니다. 그래서 새 동물 시트의 이름은 `animal_`로 시작해야 합니다.
- **그림이 준비될 때까지 변신 연출이 기다립니다.** 연출 중간에 그림을 바꾸는데, 그때까지 다 못 불러왔으면 연출을 이어 가다가 준비된 뒤 바꿉니다.
- **놓는 판단은 상태를 보고 한 곳에서 합니다.** 동물로 돌아오는 길이 여럿(Shift+우클릭, 시간 경과, 변신 금지, 도중에 귀환해 취소)이라, 길마다 놓기를 부르면 빠지는 곳이 생깁니다.
- 놓을 때는 참조를 비우고 `Resources.UnloadUnusedAssets`를 부릅니다. 특정 그림을 콕 집어 내리지 않는 것은, 튜토리얼 치즈와 보통 치즈처럼 같은 그림을 둘이 쓰는 동안 남의 그림을 내리지 않기 위해서입니다.

## 변신 가능 반짝임은 동물 뒤의 빛 테두리입니다

소녀로 변신할 수 있게 된 동물 뒤에 노란 빛 테두리(`ReadyGlow`)가 깜박입니다. 언제 보일지는 유저 설정의 "소녀 변신 가능 시 반짝임"이 정합니다(Figma 옵션 - 일반).

- **변신할 때까지**(기본): 좌클릭해도 멈추지 않습니다. 좌클릭은 쓰담이라, 클릭으로 끄면 계속 쓰다듬던 사람이 변신할 수 있다는 신호를 놓칩니다. Figma 문구는 "좌클릭할 때까지 반짝이기"인데, 이 이유로 바꾸기로 기획과 합의했습니다(2026-12-26). Figma 문구는 아직 옛 문구입니다.
- **마우스를 올릴 때만**: 올려 둔 동안 반짝이고, 좌클릭해도 멈추지 않습니다.
- **소녀 변신 금지가 켜져 있으면 반짝이지 않습니다.** 설정 창의 그 줄도 고를 수 없게 흐려집니다. 고른 값은 남습니다.
- **튜토리얼 동안에는 반짝이지 않습니다.** 우클릭을 알려 주는 안내 그림이 이미 있습니다.
- 자는 중처럼 지금 잠깐 변신할 수 없는 상태는 따지지 않습니다. 따지면 상태가 바뀔 때마다 켜졌다 꺼져 산만합니다.
- 방식은 구름의 빛 테두리와 같습니다([interaction-hit.md](interaction-hit.md)). 고양이는 흰색이 아니라서 색을 곱하는 대신 덧입히는 재질을 씁니다. 콜라이더는 달지 않습니다.
