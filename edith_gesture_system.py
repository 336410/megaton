
import asyncio
import websockets
import json
import cv2
import mediapipe as mp
import math
from collections import deque, Counter

import threading


connected_clients = set()
websocket_loop = None


async def handle_client(websocket):
    connected_clients.add(websocket)
    print("Unity 연결 성공!")

    try:
        await websocket.wait_closed()
    finally:
        connected_clients.remove(websocket)
        print("Unity 연결 종료")


async def websocket_server():
    global websocket_loop

    websocket_loop = asyncio.get_running_loop()

    async with websockets.serve(
        handle_client,
        "127.0.0.1",
        8765
    ):
        print("WebSocket 서버 실행 중: ws://127.0.0.1:8765")
        await asyncio.Future()


def start_websocket_server():
    asyncio.run(websocket_server())



threading.Thread(
    target=start_websocket_server,
    daemon=True
).start()


async def broadcast_to_unity(data):
    if connected_clients:
        message = json.dumps(data)

        await asyncio.gather(
            *[
                client.send(message)
                for client in connected_clients
            ]
        )


def send_to_unity(data):
    if websocket_loop is not None:
        asyncio.run_coroutine_threadsafe(
            broadcast_to_unity(data),
            websocket_loop
        )



BaseOptions = mp.tasks.BaseOptions
HandLandmarker = mp.tasks.vision.HandLandmarker
HandLandmarkerOptions = mp.tasks.vision.HandLandmarkerOptions
RunningMode = mp.tasks.vision.RunningMode

options = HandLandmarkerOptions(
    base_options=BaseOptions(
        model_asset_path="hand_landmarker.task"
    ),
    running_mode=RunningMode.VIDEO,
    num_hands=2
)

landmarker = HandLandmarker.create_from_options(options)




def distance(a, b):
    return math.sqrt(
        (a.x - b.x) ** 2 +
        (a.y - b.y) ** 2 +
        (a.z - b.z) ** 2
    )



def get_finger_states(hand):

    states = {}

    fingers = {
        "index": (5, 6, 8),
        "middle": (9, 10, 12),
        "ring": (13, 14, 16),
        "pinky": (17, 18, 20)
    }

    for name, (base, joint, tip) in fingers.items():

        tip_distance = distance(hand[tip], hand[0])
        joint_distance = distance(hand[joint], hand[0])

        states[name] = tip_distance > joint_distance * 1.15

    
    thumb_tip = distance(hand[4], hand[5])
    thumb_joint = distance(hand[3], hand[5])

    states["thumb"] = thumb_tip > thumb_joint * 1.15

    return states




def classify_gesture(hand, states):

    thumb = states["thumb"]

    thumb_dx = hand[4].x - hand[3].x
    thumb_dy = hand[4].y - hand[3].y
    index = states["index"]
    middle = states["middle"]
    ring = states["ring"]
    pinky = states["pinky"]

    
    palm_size = distance(hand[0], hand[9])

    tip_distance = distance(hand[4], hand[8])
    joint_distance = distance(hand[4], hand[7])

    ratio = tip_distance / palm_size
    joint_ratio = joint_distance / palm_size

    print(
        f"Thumb DX: {thumb_dx:.3f} | "
        f"Thumb DY: {thumb_dy:.3f} | "
        f"Tip Ratio: {ratio:.3f} | "
        f"Joint Ratio: {joint_ratio:.3f} | "
        f"Thumb: {thumb} | "
        f"Index: {index} | "
        f"Middle: {middle} | "
        f"Ring: {ring} | "
        f"Pinky: {pinky}"
)

    print(
        f"Ratio: {ratio:.3f} | "
        f"Thumb: {thumb} | "
        f"Index: {index} | "
        f"Middle: {middle} | "
        f"Ring: {ring} | "
        f"Pinky: {pinky}"
    )

    
    if all(states.values()):
        return "open_palm"

    
    if (
        index
        and not middle
        and not ring
        and not pinky
):
        return "point"
   
    
    if (
        thumb
        and ratio < 0.25
        and joint_ratio < 0.35
        and not middle
        and not ring
        and not pinky
):
        return "pinch"


    
    if (
        thumb
        and not index
        and not middle
        and not ring
        and not pinky
        and ratio >= 0.35
):
        return "thumbs_up"

    
    if (
        not index
        and not middle
        and not ring
        and not pinky
):
        return "fist"


    return "unknown"



histories = {
    "Left": deque(maxlen=7),
    "Right": deque(maxlen=7)
}




cap = cv2.VideoCapture(0)
frame_count = 0

print("EDITH 손동작 인식 시스템 시작!")
print("Q를 누르면 종료됩니다.")


smoothed_positions = {
    "Left": None,
    "Right": None
}

SMOOTHING = 0.3

while True:

    ret, frame = cap.read()

    if not ret:
        break

    frame = cv2.flip(frame, 1)

    frame_count += 1

    height, width, _ = frame.shape

    rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)

    mp_image = mp.Image(
        image_format=mp.ImageFormat.SRGB,
        data=rgb
    )

    results = landmarker.detect_for_video(
        mp_image,
        frame_count * 33
    )

    if results.hand_landmarks:

        detected_hands = set()

        connections = [
            (0, 1), (1, 2), (2, 3), (3, 4),
            (0, 5), (5, 6), (6, 7), (7, 8),
            (5, 9), (9, 10), (10, 11), (11, 12),
            (9, 13), (13, 14), (14, 15), (15, 16),
            (13, 17), (17, 18), (18, 19), (19, 20),
            (0, 17)
        ]

        for hand_index, hand in enumerate(results.hand_landmarks):

          
            hand_label = results.handedness[hand_index][0].category_name

            if hand_label == "Left":
                hand_label = "Right"

            else:
                hand_label = "Left"

        
            points = []

            for landmark in hand:
                x = int(landmark.x * width)
                y = int(landmark.y * height)
                points.append((x, y))

          
            for start, end in connections:
                cv2.line(frame, points[start], points[end], (0, 255, 0), 2)

       
            for point in points:
                cv2.circle(frame, point, 5, (0, 0, 255), -1)

         
            states = get_finger_states(hand)
            gesture = classify_gesture(hand, states)

            print(hand_label, "RAW GESTURE:", gesture)
            


            history = histories[hand_label]
            history.append(gesture)

            counts = Counter(history)

            if counts:
                stable_gesture, count = counts.most_common(1)[0]

                if count < 4:
                    stable_gesture = "unknown"
            else:
                stable_gesture = "unknown"

     
            print(
                hand_label,
                "HISTORY:", list(history),
                "RESULT:", stable_gesture,
                "COUNT:", count if counts else 0
            )
                            
            
            center_x = sum(p.x for p in hand) / len(hand)
            center_y = sum(p.y for p in hand) / len(hand)


            previous = smoothed_positions[hand_label]


            if previous is None:
                smooth_x = center_x
                smooth_y = center_y

            else:
                smooth_x = (
                    SMOOTHING * center_x
                    + (1 - SMOOTHING) * previous[0]
                )

                smooth_y = (
                    SMOOTHING * center_y
                    + (1 - SMOOTHING) * previous[1]
                )

           
            smoothed_positions[hand_label] = (smooth_x, smooth_y)

           
            screen_x = int(smooth_x * width)
            screen_y = int(smooth_y * height)

           
            cv2.circle(
                frame,
                (screen_x, screen_y),
                8,
                (255, 0, 0),
                -1
            )

          
            send_to_unity({
                "hand": hand_label,
                "gesture": stable_gesture,
                "x": float(smooth_x),
                "y": float(smooth_y)
            })

            
            text_y = 40 + hand_index * 80

            cv2.putText(
                frame,
                f"{hand_label}: {stable_gesture}",
                (20, text_y),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.8,
                (0, 255, 0),
                2
            )

            cv2.putText(
                frame,
                f"Position: {screen_x}, {screen_y}",
                (20, text_y + 30),
                cv2.FONT_HERSHEY_SIMPLEX,
                0.6,
                (255, 255, 0),
                2
            )

    else:

        histories["Left"].clear()
        histories["Right"].clear()

        cv2.putText(
            frame,
            "NO GESTURE",
            (20, 40),
            cv2.FONT_HERSHEY_SIMPLEX,
            0.9,
            (0, 0, 255),
            2
        )



cap.release()
landmarker.close()
cv2.destroyAllWindows()

print("EDITH 종료!")
