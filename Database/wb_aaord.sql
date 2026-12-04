-- 처방 (수납별 영양제 구매내역)
CREATE TABLE `wb_aaord` (
  `RcpNo`      int NOT NULL         COMMENT '영수번호 (wb_aarcp.RcpNo)',
  `RcpDate`    varchar(8) NOT NULL  COMMENT '수납일자',
  `PtNo`       varchar(8) NOT NULL  COMMENT '환자번호',
  `OrdDate`    varchar(8) NOT NULL  COMMENT '처방일자',
  `HerbCd`     varchar(10) DEFAULT NULL COMMENT '영양제 코드',
  `BasAmt`     int DEFAULT NULL     COMMENT '단가',
  `Qty`        int DEFAULT NULL     COMMENT '수량',
  `CalcAmt`    int DEFAULT NULL     COMMENT '계산금액 (무료는 0)',
  `FreeYn`     char(1) DEFAULT NULL COMMENT '무료여부 (1: 무료, 0: 유료)',
  `StsCls`     char(1) DEFAULT NULL COMMENT '상태 (0: 정상, 1: 취소/취소분)',
  `RegDate`    varchar(8) DEFAULT NULL COMMENT '생성일자',
  `RegTime`    varchar(6) DEFAULT NULL COMMENT '생성시간',
  `ModifyDate` varchar(8) DEFAULT NULL COMMENT '수정일자',
  `ModifyTime` varchar(6) DEFAULT NULL COMMENT '수정시간'
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_0900_ai_ci COMMENT='처방';
