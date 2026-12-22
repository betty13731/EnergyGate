<?php

class Zend_View_Helper_GetZoneId extends Zend_View_Helper_Abstract
{
    public function getZoneId($dts)
    {
        $result =0;
 
        //Zend_Debug::dump(date('H:i:s',strtotime($dts)),'ffff');
        //Zend_Debug::dump($this->view->zones,'gee');
        foreach ($this->view->zones as $zone){

        $endDate = (int)date('H',strtotime("+1 hours",strtotime($zone["time_end"])));

        if ($endDate == 0 ) { $endDate = 24; }

        if ( ((int)date('H',strtotime("+1 hours",strtotime($dts))) >= (int)date('H',strtotime("+1 hours",strtotime($zone["time_beg"])))) 
           && ((int)date('H',strtotime("+1 hours",strtotime($dts))) < $endDate))
        { $result = (int)$zone["zone_id"]; }
        //Zend_Debug::dump((int)date('H',strtotime("+1 hours",strtotime($dts))),'ffff');
        //Zend_Debug::dump((int)date('H',strtotime("+1 hours",strtotime($zone["time_beg"]))),'fff1'); 
        }
 
        return $result;
    }
}